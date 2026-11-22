using MediatR;
using Microsoft.EntityFrameworkCore;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Caja.Remota;
using SICAFIN.Application.Common;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Api;

internal static class RutasCaja
{
    public static void Configurar(WebApplication app)
    {
        app.MapPost("/api/v1/caja/sesion", IniciarAsync).RequireRateLimiting("ingreso-caja");
        var grupo = app.MapGroup("/api/v1/caja").AddEndpointFilter(AutorizarAsync);
        grupo.MapDelete("/sesion", (SesionHttpCaja sesion) =>
        {
            sesion.Cerrar();
            return Results.NoContent();
        });
        grupo.MapGet("/catalogo", CatalogoAsync);
        grupo.MapGet("/turno", TurnoAsync);
        grupo.MapPost("/abrir", AbrirAsync);
        grupo.MapPost("/movimiento", RegistrarAsync);
        grupo.MapPost("/cerrar", CerrarAsync);
    }

    private static async ValueTask<object?> AutorizarAsync(EndpointFilterInvocationContext invocation, EndpointFilterDelegate next)
    {
        var contexto = invocation.HttpContext;
        var sesion = contexto.RequestServices.GetRequiredService<SesionHttpCaja>();
        const string prefijo = "Bearer ";
        var encabezado = contexto.Request.Headers.Authorization.ToString();
        if (!encabezado.StartsWith(prefijo, StringComparison.OrdinalIgnoreCase)
            || !await sesion.VincularAsync(encabezado[prefijo.Length..], contexto.RequestAborted))
            return SinSesion();
        if (!sesion.Tiene(Permisos.AhorrosOperar))
            return Error<object>(DomainError.Forbidden("El usuario no tiene permiso para operar caja."));
        return await next(invocation);
    }

    private static async Task<IResult> IniciarAsync(SolicitudSesionPuesto solicitud, ISender sender,
        RegistroSesionesCaja registro, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(solicitud.Codigo) || solicitud.Codigo.Length > 100
            || string.IsNullOrEmpty(solicitud.Clave) || solicitud.Clave.Length > 1024)
            return SinSesion();

        var resultado = await sender.Send(new AutenticarUsuario(solicitud.Codigo, solicitud.Clave), ct);
        if (!resultado.EsExitoso) return SinSesion();
        if (!resultado.Valor.Permisos.Contains(Permisos.AhorrosOperar, StringComparer.Ordinal))
            return Error<SesionPuesto>(DomainError.Forbidden("El usuario no tiene permiso para operar caja."));
        return registro.Crear(resultado.Valor) is { } sesion
            ? Ok(sesion)
            : Error<SesionPuesto>(StatusCodes.Status503ServiceUnavailable, "CAPACIDAD", "Intente iniciar sesión más tarde.");
    }

    private static async Task<IResult> CatalogoAsync(SicafinDbContext db, ISender sender, IFechaOperativa fecha,
        SesionHttpCaja sesion, CancellationToken ct)
    {
        var personal = await BuscarOperadorAsync(db, sesion.UsuarioId, ct);
        if (!personal.EsExitoso) return Error<CatalogoPuesto>(personal.Errores[0]);

        var cajas = await sender.Send(new ListarCajas(true), ct);
        if (!cajas.EsExitoso) return Error<CatalogoPuesto>(cajas.Errores[0]);
        var disponibles = cajas.Valor.Where(c => c.SucursalId == personal.Valor.SucursalId
            && (c.VigenteDesde is null || c.VigenteDesde <= fecha.Hoy)
            && (c.VigenteHasta is null || c.VigenteHasta >= fecha.Hoy)).ToArray();
        return Ok(new CatalogoPuesto(disponibles, personal.Valor.Id));
    }

    private static async Task<IResult> TurnoAsync(SicafinDbContext db, SesionHttpCaja sesion, CancellationToken ct)
        => Ok<TurnoCajaDto?>(await LeerTurnoAsync(db, sesion.Codigo, null, ct));

    private static Task<IResult> AbrirAsync(HttpContext contexto, SolicitudAbrirPuesto solicitud,
        RecibosPuesto recibos, SicafinDbContext db, SesionHttpCaja sesion)
        => recibos.EjecutarAsync(contexto, "abrir", solicitud, async ct =>
        {
            var personal = await BuscarOperadorAsync(db, sesion.UsuarioId, ct);
            if (!personal.EsExitoso) return personal.Errores[0];
            if (!await db.Cajas.AnyAsync(c => c.Id == solicitud.CajaId
                && c.SucursalId == personal.Valor.SucursalId && c.Activa, ct))
                return DomainError.Forbidden("La caja no está disponible en la agencia del operador.");
            return new AbrirTurno(solicitud.CajaId, personal.Valor.Id, solicitud.SaldoInicial, sesion.Codigo);
        });

    private static Task<IResult> RegistrarAsync(HttpContext contexto, SolicitudMovimientoPuesto solicitud,
        RecibosPuesto recibos, SesionHttpCaja sesion)
        => recibos.EjecutarAsync(contexto, "movimiento", solicitud,
            _ => Preparado(new RegistrarMovimientoTurno(solicitud.TurnoId, solicitud.Tipo, solicitud.Monto,
                sesion.Codigo, solicitud.Descripcion)));

    private static Task<IResult> CerrarAsync(HttpContext contexto, SolicitudCerrarPuesto solicitud,
        RecibosPuesto recibos, SesionHttpCaja sesion)
        => recibos.EjecutarAsync(contexto, "cerrar", solicitud,
            _ => Preparado(new CerrarTurno(solicitud.TurnoId, solicitud.SaldoConteo, sesion.Codigo)
                { SaldoSistemaRevisado = solicitud.SaldoSistemaRevisado }));

    private static Task<Resultado<IComando<Guid>>> Preparado(IComando<Guid> comando)
        => Task.FromResult(Resultado<IComando<Guid>>.Exitoso(comando));

    private static async Task<Resultado<(Guid Id, Guid SucursalId)>> BuscarOperadorAsync(
        SicafinDbContext db, Guid usuario, CancellationToken ct)
    {
        var personal = await db.Personal.AsNoTracking().Where(p => p.UsuarioId == usuario && p.Activo)
            .Select(p => new { p.Id, p.SucursalId }).Take(2).ToArrayAsync(ct);
        if (personal.Length != 1)
            return DomainError.Forbidden("Vincule la cuenta a un único operador activo antes de abrir caja.");
        return (personal[0].Id, personal[0].SucursalId);
    }

    internal static async Task<TurnoCajaDto?> LeerTurnoAsync(SicafinDbContext db, string operador, Guid? id, CancellationToken ct)
    {
        var consulta = db.TurnosCaja.AsNoTracking()
            .Where(t => EF.Functions.Collate(t.OperadorUsuario, "NOCASE") == operador);
        consulta = id.HasValue ? consulta.Where(t => t.Id == id.Value) : consulta.Where(t => t.Estado == EstadoTurno.Abierto);
        var turno = await consulta.Select(t => new
        {
            t.Id, t.CajaId, t.PersonalId, t.AperturaEn, t.AbiertoPor, t.SaldoInicial, t.SaldoSistema,
            t.Estado, t.CierreEn, t.CerradoPor, t.SaldoConteo, t.OperadorUsuario
        }).SingleOrDefaultAsync(ct);
        return turno is null ? null : new TurnoCajaDto(turno.Id, turno.CajaId, turno.PersonalId, turno.AperturaEn,
            turno.AbiertoPor, turno.SaldoInicial, turno.SaldoSistema, turno.Estado.ToString(), turno.CierreEn, turno.CerradoPor,
            turno.SaldoConteo, turno.SaldoConteo - turno.SaldoSistema, []) { OperadorUsuario = turno.OperadorUsuario };
    }

    internal static IResult Ok<T>(T valor) => Results.Ok(new RespuestaPuesto<T>(valor));

    internal static IResult SinSesion() => Error<object>(StatusCodes.Status401Unauthorized,
        "SIN_SESION", "Inicie sesión para continuar.");

    internal static IResult Error<T>(DomainError error) => Error<T>(error.Codigo switch
    {
        "FORBIDDEN" => StatusCodes.Status403Forbidden,
        "NOT_FOUND" => StatusCodes.Status404NotFound,
        "CONFLICT" => StatusCodes.Status409Conflict,
        _ => StatusCodes.Status400BadRequest
    }, error.Codigo, error.Mensaje);

    internal static IResult Error<T>(int estado, string codigo, string mensaje)
        => Results.Json(new RespuestaPuesto<T>(default, codigo, mensaje), statusCode: estado);
}
