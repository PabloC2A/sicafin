using System.Data.Common;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Dominio.Comun;


namespace SICAFIN.Aplicacion.Comun;

/// <summary>
/// Template Method de solo lectura para autorizar y ejecutar consultas sin adquirir
/// <c>BEGIN IMMEDIATE</c>, evitando contención de escritura en SQLite y centralizando
/// validación de sesión, política de permisos y traducción de errores de base de datos.
/// </summary>
public sealed class EjecutorConsultaAutorizada
{
    private readonly ISesion _sesion;
    private readonly ISesionUsuarioRepositorio _sesiones;
    private readonly ITraductorErrores _traductorErrores;

    /// <summary>Inicializa el ejecutor de consultas autorizadas.</summary>
    public EjecutorConsultaAutorizada(
        ISesion sesion,
        ISesionUsuarioRepositorio sesiones,
        ITraductorErrores traductorErrores)
    {
        ArgumentNullException.ThrowIfNull(sesion);
        ArgumentNullException.ThrowIfNull(sesiones);
        ArgumentNullException.ThrowIfNull(traductorErrores);

        _sesion = sesion;
        _sesiones = sesiones;
        _traductorErrores = traductorErrores;
    }

    /// <summary>
    /// Crea una política de autorización que exige al menos uno de los roles o permisos indicados.
    /// </summary>
    public static Func<RolesYPermisosUsuario, Resultado> PoliticaAlgunoDe(
        string mensajeDenegado,
        IReadOnlyList<string> rolesPermitidos,
        IReadOnlyList<string> permisosPermitidos,
        bool excluirSoloAuditor = false)
    {
        var politica = PoliticaAutorizacion.AlgunoDe(mensajeDenegado, rolesPermitidos, permisosPermitidos, excluirSoloAuditor);
        return politica.Evaluar;
    }

    /// <summary>Autoriza la sesión humana actual contra una política declarativa sin abrir transacción.</summary>
    public Task<RespuestaAplicacion<bool>> AutorizarParaServicioAsync(
        PoliticaAutorizacion politica,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(politica);
        return AutorizarParaServicioAsync(politica.Evaluar, ct);
    }

    /// <summary>Valida sesión humana, autoriza en solo lectura contra política declarativa y ejecuta la consulta.</summary>
    public Task<RespuestaAplicacion<T>> EjecutarParaServicioAsync<T>(
        PoliticaAutorizacion politica,
        Func<Guid, CancellationToken, Task<Resultado<T>>> consulta,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(politica);
        return EjecutarParaServicioAsync(politica.Evaluar, consulta, ct);
    }

    /// <summary>Autoriza la sesión humana actual contra una política de lectura sin abrir transacción de escritura.</summary>
    public async Task<RespuestaAplicacion<bool>> AutorizarParaServicioAsync(
        Func<RolesYPermisosUsuario, Resultado> politica,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(politica);

        var actor = ValidarSesionHumana();
        if (actor.EsFallo)
        {
            return RespuestaAplicacion.Desde<bool>(actor.Error);
        }

        try
        {
            var rolesYPermisos = await _sesiones.ObtenerRolesYPermisos(actor.Valor, ct).ConfigureAwait(false);
            var autorizacion = politica(rolesYPermisos);
            return autorizacion.EsFallo
                ? RespuestaAplicacion.Desde<bool>(autorizacion.Error)
                : RespuestaAplicacion.Exito(true);
        }
        catch (DbException ex)
        {
            return RespuestaAplicacion.Desde<bool>(_traductorErrores.Traducir(ex));
        }
    }

    /// <summary>Valida sesión humana, autoriza en solo lectura y ejecuta la consulta delegada.</summary>
    public async Task<RespuestaAplicacion<T>> EjecutarParaServicioAsync<T>(
        Func<RolesYPermisosUsuario, Resultado> politica,
        Func<Guid, CancellationToken, Task<Resultado<T>>> consulta,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(politica);
        ArgumentNullException.ThrowIfNull(consulta);

        var actor = ValidarSesionHumana();
        if (actor.EsFallo)
        {
            return RespuestaAplicacion.Desde<T>(actor.Error);
        }

        try
        {
            var rolesYPermisos = await _sesiones.ObtenerRolesYPermisos(actor.Valor, ct).ConfigureAwait(false);
            var autorizacion = politica(rolesYPermisos);
            if (autorizacion.EsFallo)
            {
                return RespuestaAplicacion.Desde<T>(autorizacion.Error);
            }

            var resultado = await consulta(actor.Valor, ct).ConfigureAwait(false);
            return RespuestaAplicacion.Desde(resultado);
        }
        catch (DbException ex)
        {
            return RespuestaAplicacion.Desde<T>(_traductorErrores.Traducir(ex));
        }
    }

    private Resultado<Guid> ValidarSesionHumana() =>
        !_sesion.Autenticada || _sesion.EsSistema || _sesion.UsuarioId is not { } actorId || actorId == Guid.Empty
            ? Error.Funcional(
                "E-SEG-SESION",
                "Debe mantener una sesión humana autenticada y activa para ejecutar esta consulta.")
            : actorId;
}
