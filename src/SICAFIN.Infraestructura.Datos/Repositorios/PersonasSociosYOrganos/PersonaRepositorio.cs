using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.PersonasSociosYOrganos;
using SICAFIN.Dominio.PersonasSociosYOrganos;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.PersonasSociosYOrganos;

/// <summary>
/// Repositorio SQL directo con Dapper para la raíz de agregado <see cref="Persona"/>
/// (<c>per_persona</c>; SCRUM-40, ADR-035).
/// </summary>
public sealed class PersonaRepositorio : IPersonaRepositorio
{
    private const string SqlObtenerPorId = """
        SELECT persona_id AS PersonaId,
               tipo_persona AS TipoPersona,
               tipo_identificacion AS TipoIdentificacion,
               identificacion AS Identificacion,
               nombres AS Nombres,
               apellidos AS Apellidos,
               razon_social AS RazonSocial
        FROM per_persona
        WHERE persona_id = @personaId
        LIMIT 1;
        """;

    private readonly IConsentimientoDatosRepositorio _consentimientos;

    /// <summary>Inicializa el repositorio garantizando manejadores de tipo y lectura de consentimientos.</summary>
    public PersonaRepositorio(IConsentimientoDatosRepositorio consentimientos)
    {
        ArgumentNullException.ThrowIfNull(consentimientos);
        ManejadoresDeTipo.Registrar();
        _consentimientos = consentimientos;
    }

    /// <inheritdoc />
    public async Task<Persona?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid personaId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaPersona>(
            transaccion,
            SqlObtenerPorId,
            new { personaId },
            ct).ConfigureAwait(false);

        if (fila is null)
        {
            return null;
        }

        var historial = await _consentimientos.ListarPorPersona(transaccion, personaId, ct).ConfigureAwait(false);
        return Persona.Reconstruir(
            fila.PersonaId,
            fila.TipoPersona,
            fila.TipoIdentificacion,
            fila.Identificacion,
            fila.Nombres,
            fila.Apellidos,
            fila.RazonSocial,
            historial);
    }

    private sealed record FilaPersona(
        Guid PersonaId,
        string TipoPersona,
        string TipoIdentificacion,
        string Identificacion,
        string Nombres,
        string? Apellidos,
        string? RazonSocial);
}
