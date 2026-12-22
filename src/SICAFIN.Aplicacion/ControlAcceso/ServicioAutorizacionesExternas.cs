using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Dominio.Autorizaciones;
using SICAFIN.Dominio.Bitacora;
using SICAFIN.Dominio.Comun;

namespace SICAFIN.Aplicacion.ControlAcceso;

/// <summary>Comando idempotente para registrar una referencia de autorización institucional externa.</summary>
public sealed record RegistrarAutorizacionExternaComando(
    Guid ComandoId,
    string Referencia,
    DateOnly? FechaAutorizacion = null,
    string? EmitidaPor = null,
    Guid? DocumentoId = null,
    string? Observacion = null);

/// <summary>Proyección libre de dominio de una referencia de autorización institucional externa.</summary>
public sealed record AutorizacionExternaDto(
    Guid AutorizacionId,
    string Referencia,
    DateOnly? FechaAutorizacion,
    string? EmitidaPor,
    Guid? DocumentoId,
    string? Observacion,
    Guid RegistradoPor,
    DateTimeOffset RegistradoEn);

/// <summary>
/// Gestiona referencias de autorizaciones externas (actas, oficios, resoluciones tomadas fuera de SICAFIN)
/// desacoplando las operaciones financieras de la administración interna de órganos y asambleas.
/// </summary>
public sealed class ServicioAutorizacionesExternas
{
    private const string OperacionRegistrar = "autorizaciones.registrar_externa";
    private const string EntidadTabla = "aut_referencia_autorizacion";

    private readonly EjecutorComandoIdempotente _ejecutor;
    private readonly IReferenciaAutorizacionRepositorio _autorizaciones;
    private readonly IEventoOperacionRepositorio _historial;
    private readonly ISesion _sesion;
    private readonly TimeProvider _reloj;
    private readonly ISesionUsuarioRepositorio? _sesiones;

    /// <summary>Crea el servicio.</summary>
    public ServicioAutorizacionesExternas(
        EjecutorComandoIdempotente ejecutor,
        IReferenciaAutorizacionRepositorio autorizaciones,
        IEventoOperacionRepositorio historial,
        ISesion sesion,
        TimeProvider reloj,
        ISesionUsuarioRepositorio? sesiones = null)
    {
        ArgumentNullException.ThrowIfNull(ejecutor);
        ArgumentNullException.ThrowIfNull(autorizaciones);
        ArgumentNullException.ThrowIfNull(historial);
        ArgumentNullException.ThrowIfNull(sesion);
        ArgumentNullException.ThrowIfNull(reloj);
        _ejecutor = ejecutor;
        _autorizaciones = autorizaciones;
        _historial = historial;
        _sesion = sesion;
        _reloj = reloj;
        _sesiones = sesiones;
    }

    /// <summary>Registra una referencia de autorización externa de manera idempotente y trazable.</summary>
    public Task<Resultado<AutorizacionExternaDto>> Registrar(
        RegistrarAutorizacionExternaComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);
        if (comando.ComandoId == Guid.Empty)
        {
            return Task.FromResult<Resultado<AutorizacionExternaDto>>(
                Error.Funcional("E-COM-COMANDO-INVALIDO", "El identificador del comando es obligatorio."));
        }

        if (!_sesion.Autenticada || _sesion.EsSistema
            || _sesion.UsuarioId is not { } actorId || actorId == Guid.Empty
            || _sesion.SesionId is not { } sesionId || sesionId == Guid.Empty)
        {
            return Task.FromResult<Resultado<AutorizacionExternaDto>>(
                Error.Funcional("E-SEG-SESION", "Debe iniciar sesión para registrar una referencia de autorización."));
        }

        return _ejecutor.Ejecutar(new EstrategiaRegistrar(this, comando, actorId, sesionId), ct);
    }

    /// <summary>Lista las referencias de autorización institucional registradas.</summary>
    public async Task<Resultado<IReadOnlyList<AutorizacionExternaDto>>> Listar(
        string? filtroReferencia = null,
        int limite = 100,
        CancellationToken ct = default)
    {
        if (!_sesion.Autenticada || _sesion.EsSistema
            || _sesion.UsuarioId is not { } actorId || actorId == Guid.Empty)
        {
            return Error.Funcional("E-SEG-SESION", "Debe iniciar sesión para consultar referencias de autorización.");
        }

        if (_sesiones is not null)
        {
            var rolesYPermisos = await _sesiones.ObtenerRolesYPermisos(actorId, ct).ConfigureAwait(false);
            if (rolesYPermisos.Permisos.Count == 0 && rolesYPermisos.Roles.Count == 0)
            {
                return Error.Funcional(
                    "E-SEG-PERMISO-DENEGADO",
                    "No cuenta con permiso vigente para consultar referencias de autorización.");
            }
        }

        var items = await _autorizaciones.Listar(filtroReferencia, limite, ct).ConfigureAwait(false);
        return items.Select(Mapear).ToList();
    }

    /// <summary>Registra una referencia de autorización externa en proyección desacoplada de dominio para gRPC.</summary>
    public async Task<RespuestaAplicacion<AutorizacionExternaDto>> RegistrarParaServicio(
        RegistrarAutorizacionExternaComando comando,
        CancellationToken ct = default) =>
        RespuestaAplicacion.Desde(await Registrar(comando, ct).ConfigureAwait(false));

    /// <summary>Lista referencias de autorización externa en proyección desacoplada de dominio para gRPC.</summary>
    public async Task<RespuestaAplicacion<IReadOnlyList<AutorizacionExternaDto>>> ListarParaServicio(
        string? filtroReferencia = null,
        int limite = 100,
        CancellationToken ct = default) =>
        RespuestaAplicacion.Desde(
            await Listar(filtroReferencia, limite, ct).ConfigureAwait(false));

    private sealed class EstrategiaRegistrar(
        ServicioAutorizacionesExternas servicio,
        RegistrarAutorizacionExternaComando comando,
        Guid actorId,
        Guid sesionId) : IEstrategiaComandoIdempotente<AutorizacionExternaDto>
    {
        public Guid ComandoId => comando.ComandoId;
        public string Operacion => OperacionRegistrar;
        public string EntidadTabla => ServicioAutorizacionesExternas.EntidadTabla;

        public async Task<Resultado<SalidaComando<AutorizacionExternaDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default)
        {
            var auth = await servicio.VerificarAutorizacionEscrituraAsync(transaccion, actorId, ct).ConfigureAwait(false);
            if (auth.EsFallo)
            {
                return auth.Error;
            }
            var ahora = servicio._reloj.GetUtcNow();
            var id = Guid.CreateVersion7();
            var creacion = ReferenciaAutorizacion.Crear(
                id,
                comando.Referencia,
                comando.FechaAutorizacion,
                comando.EmitidaPor,
                comando.DocumentoId,
                comando.Observacion,
                actorId,
                ahora);
            if (creacion.EsFallo)
            {
                return creacion.Error;
            }

            await servicio._autorizaciones.Insertar(transaccion, creacion.Valor, ct).ConfigureAwait(false);

            var evento = EventoOperacionAuditoria.Crear(
                Guid.CreateVersion7(),
                sesionId,
                actorId,
                comando.ComandoId,
                ahora,
                "AUTORIZACIONES",
                OperacionRegistrar,
                EntidadTabla,
                id.ToString("D"),
                ResultadoEventoOperacion.Exito,
                autorizacionId: id,
                detalleResumen: $"Referencia externa registrada: {creacion.Valor.Referencia}");
            if (evento.EsExito)
            {
                await servicio._historial.Insertar(transaccion, evento.Valor, ct).ConfigureAwait(false);
            }

            var dto = Mapear(creacion.Valor);
            return new SalidaComando<AutorizacionExternaDto>(id.ToString("D"), dto);
        }
    }

    private async Task<Resultado> VerificarAutorizacionEscrituraAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        CancellationToken ct)
    {
        if (_sesiones is null)
        {
            return _sesion.Roles.Contains("AUDITOR", StringComparer.Ordinal)
                ? Error.Funcional("E-SEG-PERMISO-DENEGADO", "El rol Auditor es de solo lectura y no puede registrar autorizaciones externas.")
                : Resultado.Exito();
        }

        var rolesYPermisos = await _sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        if (rolesYPermisos.Roles.Contains("AUDITOR", StringComparer.Ordinal))
        {
            return Error.Funcional(
                "E-SEG-PERMISO-DENEGADO",
                "El rol Auditor es de solo lectura y no puede registrar autorizaciones externas.");
        }

        if (rolesYPermisos.Permisos.Count == 0)
        {
            return Error.Funcional(
                "E-SEG-PERMISO-DENEGADO",
                "No cuenta con permiso vigente para registrar referencias de autorización externa.");
        }

        return Resultado.Exito();
    }

    private static AutorizacionExternaDto Mapear(ReferenciaAutorizacion a) => new(
        a.AutorizacionId,
        a.Referencia,
        a.FechaAutorizacion,
        a.EmitidaPor,
        a.DocumentoId,
        a.Observacion,
        a.RegistradoPor,
        a.RegistradoEn);
}
