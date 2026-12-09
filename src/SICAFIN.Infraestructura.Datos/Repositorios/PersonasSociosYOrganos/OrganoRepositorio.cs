using Dapper;
using SICAFIN.Aplicacion.Gobierno;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.PersonasSociosYOrganos;

/// <summary>
/// Repositorio SQL directo con Dapper para <see cref="Organo"/>
/// (<c>gob_organo</c>; <c>SCRUM-43 / CA-11</c>, <c>DEC-101</c>, <c>ADR-035</c>; extendido por <c>SCRUM-106</c>).
/// </summary>
public sealed class OrganoRepositorio : IOrganoRepositorio
{
    private const string SqlObtenerPorId = """
        SELECT organo_id AS OrganoId,
               tipo AS TipoTexto,
               es_unipersonal AS EsUnipersonalEntero,
               modalidad_asamblea AS ModalidadAsambleaTexto
        FROM gob_organo
        WHERE organo_id = @organoId
        LIMIT 1;
        """;

    private const string SqlInsertar = """
        INSERT INTO gob_organo (
            organo_id, tipo, es_unipersonal, modalidad_asamblea
        ) VALUES (
            @organoId, @tipo, @esUnipersonal, @modalidadAsamblea
        );
        """;

    /// <summary>Inicializa el repositorio garantizando el registro de manejadores SQLite.</summary>
    public OrganoRepositorio()
    {
        ManejadoresDeTipo.Registrar();
    }

    /// <inheritdoc />
    public async Task<Organo?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid organoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaOrgano>(
            transaccion,
            SqlObtenerPorId,
            new { organoId },
            ct).ConfigureAwait(false);

        if (fila is null)
        {
            return null;
        }

        var tipo = Organo.ParsearTipo(fila.TipoTexto);
        var modalidad = Organo.ParsearModalidadAsamblea(fila.ModalidadAsambleaTexto);
        if (tipo.EsFallo || modalidad.EsFallo)
        {
            throw new InvalidOperationException("Los valores almacenados del órgano institucional no son válidos.");
        }

        return Organo.Reconstruir(
            Guid.ParseExact(fila.OrganoId, "D"),
            tipo.Valor,
            fila.EsUnipersonalEntero == 1,
            modalidad.Valor);
    }

    /// <inheritdoc />
    public Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        Organo organo,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(organo);

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlInsertar,
                new
                {
                    organoId = organo.OrganoId,
                    tipo = organo.TipoComoTexto(),
                    esUnipersonal = organo.EsUnipersonal ? 1 : 0,
                    modalidadAsamblea = organo.ModalidadAsambleaComoTexto(),
                },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    private sealed class FilaOrgano
    {
        public string OrganoId { get; init; } = string.Empty;
        public string TipoTexto { get; init; } = string.Empty;
        public long EsUnipersonalEntero { get; init; }
        public string ModalidadAsambleaTexto { get; init; } = string.Empty;
    }
}
