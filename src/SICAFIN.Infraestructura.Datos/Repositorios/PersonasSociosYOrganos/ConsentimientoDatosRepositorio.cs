using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.PersonasSociosYOrganos;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Identidad;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.PersonasSociosYOrganos;

/// <summary>
/// Repositorio SQL directo con Dapper para <see cref="ConsentimientoDatos"/>
/// (<c>per_consentimiento_datos</c>; SCRUM-40, ADR-035).
/// </summary>
public sealed class ConsentimientoDatosRepositorio : IConsentimientoDatosRepositorio
{
    private const string SqlListarPorPersona = """
        SELECT consentimiento_id AS ConsentimientoId,
               persona_id AS PersonaId,
               finalidad AS Finalidad,
               otorgado AS OtorgadoEntero,
               fecha AS FechaUtc,
               archivo_id AS ArchivoId
        FROM per_consentimiento_datos
        WHERE persona_id = @personaId
        ORDER BY rowid ASC;
        """;

    private const string SqlObtenerPorId = """
        SELECT consentimiento_id AS ConsentimientoId,
               persona_id AS PersonaId,
               finalidad AS Finalidad,
               otorgado AS OtorgadoEntero,
               fecha AS FechaUtc,
               archivo_id AS ArchivoId
        FROM per_consentimiento_datos
        WHERE consentimiento_id = @consentimientoId
        LIMIT 1;
        """;

    private const string SqlInsertarConsentimiento = """
        INSERT INTO per_consentimiento_datos (
            consentimiento_id, persona_id, finalidad, otorgado, fecha, archivo_id
        ) VALUES (
            @consentimientoId, @personaId, @finalidad, @otorgado, @fechaUtc, @archivoId
        );
        """;

    /// <summary>Inicializa el repositorio garantizando el registro de manejadores SQLite.</summary>
    public ConsentimientoDatosRepositorio()
    {
        ManejadoresDeTipo.Registrar();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ConsentimientoDatos>> ListarPorPersona(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid personaId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var filas = await ConsultaSql.ConsultarEnTransaccion<FilaConsentimiento>(
            transaccion,
            SqlListarPorPersona,
            new { personaId },
            ct).ConfigureAwait(false);

        return filas.Select(Mapear).ToArray();
    }

    /// <inheritdoc />
    public async Task<ConsentimientoDatos?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid consentimientoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaConsentimiento>(
            transaccion,
            SqlObtenerPorId,
            new { consentimientoId },
            ct).ConfigureAwait(false);

        return fila is null ? null : Mapear(fila);
    }

    private static ConsentimientoDatos Mapear(FilaConsentimiento f) =>
        ConsentimientoDatos.Reconstruir(
            f.ConsentimientoId,
            f.PersonaId,
            f.Finalidad,
            f.OtorgadoEntero != 0,
            f.FechaUtc,
            f.ArchivoId);

    /// <inheritdoc />
    public Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        ConsentimientoDatos consentimiento,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(consentimiento);

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlInsertarConsentimiento,
                new
                {
                    consentimientoId = consentimiento.ConsentimientoId,
                    personaId = consentimiento.PersonaId,
                    finalidad = consentimiento.Finalidad,
                    otorgado = consentimiento.Otorgado ? 1L : 0L,
                    fechaUtc = consentimiento.FechaUtc,
                    archivoId = consentimiento.ArchivoId,
                },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    private sealed record FilaConsentimiento(
        Guid ConsentimientoId,
        Guid PersonaId,
        string Finalidad,
        long OtorgadoEntero,
        DateTimeOffset FechaUtc,
        Guid? ArchivoId);
}
