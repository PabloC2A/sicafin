using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Dominio.Comun;

namespace SICAFIN.Aplicacion.Comun;

/// <summary>
/// Facade de contexto del actor autenticado: unifica sesión, validación de actor humano
/// y evaluación de políticas RBAC tanto en solo lectura como dentro de una transacción.
/// </summary>
public interface IContextoActor
{
    /// <summary>Identificador del usuario autenticado (o <see cref="Guid.Empty"/> si no hay actor humano).</summary>
    Guid UsuarioId { get; }

    /// <summary>Indica si el actor actual es un usuario humano autenticado.</summary>
    bool EsHumano { get; }

    /// <summary>Indica si el contexto corresponde a un proceso de sistema.</summary>
    bool EsProcesoSistema { get; }

    /// <summary>Exige una sesión humana válida y devuelve el identificador del actor.</summary>
    Resultado<Guid> RequerirActorHumano();

    /// <summary>Obtiene roles y permisos vigentes del actor actual en modo solo lectura.</summary>
    Task<Resultado<RolesYPermisosUsuario>> ObtenerRolesYPermisosAsync(CancellationToken ct = default);

    /// <summary>Obtiene roles y permisos vigentes del actor actual dentro de la transacción activa.</summary>
    Task<Resultado<RolesYPermisosUsuario>> ObtenerRolesYPermisosAsync(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default);

    /// <summary>Autoriza al actor actual contra una política declarativa sin abrir transacción de escritura.</summary>
    Task<Resultado<Guid>> AutorizarAsync(PoliticaAutorizacion politica, CancellationToken ct = default);

    /// <summary>Autoriza al actor actual contra una política declarativa dentro de la transacción activa.</summary>
    Task<Resultado<Guid>> AutorizarAsync(
        ITransaccionUnidadDeTrabajo transaccion,
        PoliticaAutorizacion politica,
        CancellationToken ct = default);
}

/// <summary>Implementación estándar de <see cref="IContextoActor"/>.</summary>
public sealed class ContextoActor : IContextoActor
{
    private readonly ISesion _sesion;
    private readonly ISesionUsuarioRepositorio _sesiones;

    /// <summary>Inicializa la fachada de contexto del actor.</summary>
    public ContextoActor(ISesion sesion, ISesionUsuarioRepositorio sesiones)
    {
        ArgumentNullException.ThrowIfNull(sesion);
        ArgumentNullException.ThrowIfNull(sesiones);

        _sesion = sesion;
        _sesiones = sesiones;
    }

    /// <inheritdoc />
    public Guid UsuarioId => _sesion.UsuarioId ?? Guid.Empty;

    /// <inheritdoc />
    public bool EsHumano => _sesion.Autenticada && !_sesion.EsSistema && _sesion.UsuarioId is { } id && id != Guid.Empty;

    /// <inheritdoc />
    public bool EsProcesoSistema => _sesion.EsSistema;

    /// <inheritdoc />
    public Resultado<Guid> RequerirActorHumano()
    {
        if (!_sesion.Autenticada || _sesion.EsSistema || _sesion.UsuarioId is not { } usuarioId || usuarioId == Guid.Empty)
        {
            return Error.Funcional("E-SEG-SESION-REQUERIDA", "Se requiere una sesión de usuario humano válida.");
        }

        return usuarioId;
    }

    /// <inheritdoc />
    public async Task<Resultado<RolesYPermisosUsuario>> ObtenerRolesYPermisosAsync(CancellationToken ct = default)
    {
        var actor = RequerirActorHumano();
        if (actor.EsFallo)
        {
            return actor.Error;
        }

        return await _sesiones.ObtenerRolesYPermisos(actor.Valor, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<Resultado<RolesYPermisosUsuario>> ObtenerRolesYPermisosAsync(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var actor = RequerirActorHumano();
        if (actor.EsFallo)
        {
            return actor.Error;
        }

        return await _sesiones.ObtenerRolesYPermisos(transaccion, actor.Valor, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<Resultado<Guid>> AutorizarAsync(PoliticaAutorizacion politica, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(politica);

        var actor = RequerirActorHumano();
        if (actor.EsFallo)
        {
            return actor.Error;
        }

        var rolesYPermisos = await _sesiones.ObtenerRolesYPermisos(actor.Valor, ct).ConfigureAwait(false);
        var evaluacion = politica.Evaluar(rolesYPermisos);
        return evaluacion.EsFallo ? evaluacion.Error : actor.Valor;
    }

    /// <inheritdoc />
    public async Task<Resultado<Guid>> AutorizarAsync(
        ITransaccionUnidadDeTrabajo transaccion,
        PoliticaAutorizacion politica,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(politica);

        var actor = RequerirActorHumano();
        if (actor.EsFallo)
        {
            return actor.Error;
        }

        var rolesYPermisos = await _sesiones.ObtenerRolesYPermisos(transaccion, actor.Valor, ct).ConfigureAwait(false);
        var evaluacion = politica.Evaluar(rolesYPermisos);
        return evaluacion.EsFallo ? evaluacion.Error : actor.Valor;
    }
}
