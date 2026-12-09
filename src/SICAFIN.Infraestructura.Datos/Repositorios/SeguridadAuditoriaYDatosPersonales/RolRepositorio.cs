using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;

/// <summary>
/// Repositorio SQL directo con Dapper para la raíz de agregado <see cref="Rol"/>
/// (<c>aud_rol</c>, <c>aud_rol_permiso</c> y <c>aud_incompatibilidad_rol</c>; SCRUM-32, ADR-035).
/// </summary>
public sealed class RolRepositorio : IRolRepositorio
{
    private const string SqlObtenerPorId = """
        SELECT rol_id AS RolId,
               nombre AS Nombre
        FROM aud_rol
        WHERE rol_id = @rolId
        LIMIT 1;
        """;

    private const string SqlObtenerPorNombre = """
        SELECT rol_id AS RolId,
               nombre AS Nombre
        FROM aud_rol
        WHERE nombre = @nombre
        LIMIT 1;
        """;

    private const string SqlPermisosPorRol = """
        SELECT permiso AS Permiso,
               monto_limite AS MontoLimiteCentavos
        FROM aud_rol_permiso
        WHERE rol_id = @rolId
        ORDER BY permiso;
        """;

    private const string SqlIncompatibles = """
        SELECT DISTINCT CASE
                            WHEN rol_id = @rolId THEN rol_incompatible_id
                            ELSE rol_id
                        END AS RolIncompatibleId
        FROM aud_incompatibilidad_rol
        WHERE rol_id = @rolId
           OR rol_incompatible_id = @rolId
        ORDER BY RolIncompatibleId;
        """;

    private const string SqlInsertarRol = """
        INSERT INTO aud_rol (rol_id, nombre)
        VALUES (@rolId, @nombre);
        """;

    private const string SqlInsertarPermiso = """
        INSERT INTO aud_rol_permiso (rol_id, permiso, monto_limite)
        VALUES (@rolId, @permiso, @montoLimite);
        """;

    private const string SqlInsertarIncompatibilidad = """
        INSERT OR IGNORE INTO aud_incompatibilidad_rol (rol_id, rol_incompatible_id, motivo)
        VALUES (@rolId, @rolIncompatibleId, @motivo);
        """;

    /// <summary>Inicializa el repositorio garantizando el registro de los manejadores de tipo SQLite.</summary>
    public RolRepositorio()
    {
        ManejadoresDeTipo.Registrar();
    }

    /// <inheritdoc />
    public async Task<Rol?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid rolId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaRol>(
            transaccion,
            SqlObtenerPorId,
            new { rolId },
            ct).ConfigureAwait(false);

        return fila is null ? null : await HidratarRol(transaccion, fila, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<Rol?> ObtenerPorNombre(
        ITransaccionUnidadDeTrabajo transaccion,
        string nombre,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentException.ThrowIfNullOrWhiteSpace(nombre);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaRol>(
            transaccion,
            SqlObtenerPorNombre,
            new { nombre = nombre.Trim() },
            ct).ConfigureAwait(false);

        return fila is null ? null : await HidratarRol(transaccion, fila, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<IReadOnlySet<Guid>> ObtenerIncompatibles(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid rolId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var filas = await ConsultaSql.ConsultarEnTransaccion<Guid>(
            transaccion,
            SqlIncompatibles,
            new { rolId },
            ct).ConfigureAwait(false);

        return filas.ToHashSet();
    }

    /// <inheritdoc />
    public async Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        Rol rol,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(rol);

        await transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlInsertarRol,
                new { rolId = rol.RolId, nombre = rol.Nombre },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

        foreach (var permiso in rol.Permisos)
        {
            await transaccion.Conexion.ExecuteAsync(
                new CommandDefinition(
                    SqlInsertarPermiso,
                    new
                    {
                        rolId = rol.RolId,
                        permiso = permiso.Permiso,
                        montoLimite = permiso.MontoLimite.Centavos,
                    },
                    transaccion.Transaccion,
                    cancellationToken: ct)).ConfigureAwait(false);
        }

        foreach (var incompatibleId in rol.RolesIncompatibles)
        {
            await transaccion.Conexion.ExecuteAsync(
                new CommandDefinition(
                    SqlInsertarIncompatibilidad,
                    new
                    {
                        rolId = rol.RolId,
                        rolIncompatibleId = incompatibleId,
                        motivo = $"Incompatibilidad declarada al crear el rol {rol.Nombre}.",
                    },
                    transaccion.Transaccion,
                    cancellationToken: ct)).ConfigureAwait(false);
        }
    }

    private async Task<Rol> HidratarRol(
        ITransaccionUnidadDeTrabajo transaccion,
        FilaRol fila,
        CancellationToken ct)
    {
        var filasPermisos = await ConsultaSql.ConsultarEnTransaccion<FilaPermisoRol>(
            transaccion,
            SqlPermisosPorRol,
            new { rolId = fila.RolId },
            ct).ConfigureAwait(false);

        var incompatibles = await ObtenerIncompatibles(transaccion, fila.RolId, ct).ConfigureAwait(false);
        var permisos = filasPermisos
            .Select(p => new PermisoRol(p.Permiso, Dinero.DeCentavos(p.MontoLimiteCentavos)))
            .ToArray();

        return Rol.Reconstituir(fila.RolId, fila.Nombre, permisos, incompatibles);
    }

    private sealed record FilaRol(Guid RolId, string Nombre);

    private sealed record FilaPermisoRol(string Permiso, long MontoLimiteCentavos);
}
