using System.Globalization;
using Dapper;
using SICAFIN.Aplicacion.Gobierno;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Socios;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.PersonasSociosYOrganos;

/// <summary>
/// Repositorio SQL directo con Dapper para <see cref="ConceptoCargo"/>
/// (<c>per_concepto_cargo</c>; <c>SCRUM-43</c>, <c>ADR-035</c>).
/// </summary>
public sealed class ConceptoCargoRepositorio : IConceptoCargoRepositorio
{
    private const string SqlExisteSolapamiento = """
        SELECT CASE WHEN EXISTS (
            SELECT 1
            FROM per_concepto_cargo
            WHERE UPPER(codigo) = UPPER(@codigo)
              AND vigente_desde <= COALESCE(@vigenteHasta, '9999-12-31')
              AND COALESCE(vigente_hasta, '9999-12-31') >= @vigenteDesde
        ) THEN 1 ELSE 0 END;
        """;

    private const string SqlInsertar = """
        INSERT INTO per_concepto_cargo (
            concepto_id, codigo, tipo_valor, valor, vigente_desde, vigente_hasta, resolucion_id
        ) VALUES (
            @conceptoId, @codigo, @tipoValor, @valor, @vigenteDesde, @vigenteHasta, @resolucionId
        );
        """;

    private const string SqlObtenerPorId = """
        SELECT concepto_id AS ConceptoId,
               codigo AS Codigo,
               tipo_valor AS TipoValorTexto,
               valor AS Valor,
               vigente_desde AS VigenteDesdeTexto,
               vigente_hasta AS VigenteHastaTexto,
               resolucion_id AS ResolucionId
        FROM per_concepto_cargo
        WHERE concepto_id = @conceptoId
        LIMIT 1;
        """;

    /// <summary>Inicializa el repositorio garantizando el registro de manejadores SQLite.</summary>
    public ConceptoCargoRepositorio()
    {
        ManejadoresDeTipo.Registrar();
    }

    /// <inheritdoc />
    public async Task<bool> ExisteCodigoVigenteEnRango(
        ITransaccionUnidadDeTrabajo transaccion,
        string codigo,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var existe = await ConsultaSql.ConsultarUnoEnTransaccion<long>(
            transaccion,
            SqlExisteSolapamiento,
            new
            {
                codigo,
                vigenteDesde = vigenteDesde.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                vigenteHasta = vigenteHasta?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            },
            ct).ConfigureAwait(false);

        return existe == 1L;
    }

    /// <inheritdoc />
    public Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        ConceptoCargo concepto,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(concepto);

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlInsertar,
                new
                {
                    conceptoId = concepto.ConceptoId,
                    codigo = concepto.Codigo,
                    tipoValor = concepto.TipoValorComoTexto(),
                    valor = concepto.Valor,
                    vigenteDesde = concepto.VigenteDesde,
                    vigenteHasta = concepto.VigenteHasta,
                    resolucionId = concepto.ResolucionId,
                },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    /// <inheritdoc />
    public async Task<ConceptoCargo?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid conceptoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaConcepto>(
            transaccion,
            SqlObtenerPorId,
            new { conceptoId },
            ct).ConfigureAwait(false);

        if (fila is null)
        {
            return null;
        }

        var tipoValor = ConceptoCargo.ParsearTipoValor(fila.TipoValorTexto);
        if (tipoValor.EsFallo)
        {
            throw new InvalidOperationException("El tipo de valor almacenado del concepto de cargo no es válido.");
        }

        var vigenteDesde = DateOnly.ParseExact(fila.VigenteDesdeTexto, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        DateOnly? vigenteHasta = string.IsNullOrWhiteSpace(fila.VigenteHastaTexto)
            ? null
            : DateOnly.ParseExact(fila.VigenteHastaTexto, "yyyy-MM-dd", CultureInfo.InvariantCulture);

        return ConceptoCargo.Reconstruir(
            Guid.ParseExact(fila.ConceptoId, "D"),
            fila.Codigo,
            tipoValor.Valor,
            fila.Valor,
            vigenteDesde,
            vigenteHasta,
            Guid.ParseExact(fila.ResolucionId, "D"));
    }

    private sealed class FilaConcepto
    {
        public string ConceptoId { get; init; } = string.Empty;
        public string Codigo { get; init; } = string.Empty;
        public string TipoValorTexto { get; init; } = string.Empty;
        public long Valor { get; init; }
        public string VigenteDesdeTexto { get; init; } = string.Empty;
        public string? VigenteHastaTexto { get; init; }
        public string ResolucionId { get; init; } = string.Empty;
    }
}
