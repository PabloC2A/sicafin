using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.ProteccionDatos;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;

/// <summary>
/// Repositorio SQL directo con Dapper para <see cref="AccesoDatoPersonal"/> (<c>aud_log_acceso_dato</c>;
/// <c>SCRUM-62</c>, <c>SCRUM-110</c>, <c>ADR-035</c>).
/// </summary>
public sealed class AccesoDatoPersonalRepositorio : IAccesoDatoPersonalRepositorio
{
    private const string SqlInsertar = """
        INSERT INTO aud_log_acceso_dato (
            acceso_id, sesion_usuario_id, socio_id, dato, finalidad, fecha
        ) VALUES (
            @accesoId, @sesionUsuarioId, @socioId, @dato, @finalidad, @fecha
        );
        """;

    private const string SqlListarPorSocio = """
        SELECT acceso_id AS AccesoId,
               sesion_usuario_id AS SesionUsuarioId,
               socio_id AS SocioId,
               dato AS Dato,
               finalidad AS Finalidad,
               fecha AS FechaUtc
        FROM aud_log_acceso_dato
        WHERE socio_id = @socioId
        ORDER BY fecha DESC, acceso_id DESC;
        """;

    /// <summary>Inicializa el repositorio garantizando el registro de manejadores SQLite.</summary>
    public AccesoDatoPersonalRepositorio()
    {
        ManejadoresDeTipo.Registrar();
    }

    /// <inheritdoc />
    public Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        AccesoDatoPersonal acceso,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(acceso);

        return transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            SqlInsertar,
            new
            {
                accesoId = acceso.AccesoId,
                sesionUsuarioId = acceso.SesionUsuarioId,
                socioId = acceso.SocioId,
                dato = acceso.Dato,
                finalidad = acceso.Finalidad,
                fecha = acceso.FechaUtc,
            },
            transaccion.Transaccion,
            cancellationToken: ct));
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<AccesoDatoPersonal>> ListarPorSocio(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid socioId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var filas = await transaccion.Conexion.QueryAsync<FilaAccesoDato>(new CommandDefinition(
            SqlListarPorSocio,
            new { socioId },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return [.. filas.Select(static f => AccesoDatoPersonal.Reconstruir(
            f.AccesoId,
            f.SesionUsuarioId,
            f.SocioId,
            f.Dato,
            f.Finalidad,
            f.FechaUtc))];
    }

    private sealed class FilaAccesoDato
    {
        public Guid AccesoId { get; init; }
        public Guid SesionUsuarioId { get; init; }
        public Guid SocioId { get; init; }
        public string Dato { get; init; } = string.Empty;
        public string Finalidad { get; init; } = string.Empty;
        public DateTimeOffset FechaUtc { get; init; }
    }
}
