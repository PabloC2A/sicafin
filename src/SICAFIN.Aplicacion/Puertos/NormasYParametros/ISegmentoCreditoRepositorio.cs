using SICAFIN.Dominio.OriginacionDeCredito;

namespace SICAFIN.Aplicacion.Puertos.NormasYParametros;

/// <summary>Metadatos de vigencia y jerarquía de una norma registrada en <c>reg_norma</c>.</summary>
public sealed record NormaResumenRegistro(
    Guid NormaId,
    int NivelJerarquico,
    string Numero,
    DateOnly VigenteDesde,
    DateOnly? VigenteHasta);

/// <summary>
/// Puerto de persistencia para <see cref="SegmentoCredito"/> (<c>cre_segmento_credito</c>) y
/// <see cref="TasaMaxima"/> (<c>cre_tasa_maxima</c>; <c>SCRUM-63</c>, <c>ADR-035</c>).
/// </summary>
public interface ISegmentoCreditoRepositorio
{
    /// <summary>Obtiene el segmento de crédito junto con sus versiones de tasa máxima.</summary>
    Task<SegmentoCredito?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid segmentoId,
        CancellationToken ct = default);

    /// <summary>Obtiene el segmento de crédito por código normalizado junto con sus tasas máximas.</summary>
    Task<SegmentoCredito?> ObtenerPorCodigo(
        ITransaccionUnidadDeTrabajo transaccion,
        string codigo,
        CancellationToken ct = default);

    /// <summary>Inserta un nuevo segmento de crédito en <c>cre_segmento_credito</c> (<c>CU-D12.2 CA-2</c>).</summary>
    Task InsertarSegmento(
        ITransaccionUnidadDeTrabajo transaccion,
        SegmentoCredito segmento,
        CancellationToken ct = default);

    /// <summary>Obtiene los metadatos de una norma en <c>reg_norma</c>.</summary>
    Task<NormaResumenRegistro?> ObtenerNorma(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid normaId,
        CancellationToken ct = default);

    /// <summary>Cierra la vigencia de la tasa máxima abierta actualizando únicamente <c>vigente_hasta</c>.</summary>
    Task CerrarTasaMaxima(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid tasaMaximaId,
        DateOnly vigenteHasta,
        CancellationToken ct = default);

    /// <summary>Inserta una nueva versión de tasa efectiva máxima para el segmento.</summary>
    Task InsertarTasaMaxima(
        ITransaccionUnidadDeTrabajo transaccion,
        TasaMaxima tasaMaxima,
        CancellationToken ct = default);

    /// <summary>Lista en solo lectura los segmentos de crédito con sus tasas máximas.</summary>
    Task<IReadOnlyList<SegmentoCredito>> ListarSegmentosConTasas(
        Guid? segmentoId = null,
        CancellationToken ct = default);
}
