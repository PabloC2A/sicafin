namespace SICAFIN.Domain.Common;

/// <summary>
/// Redondeo de todo importe o porcentaje calculado: interés, comisiones, impuestos, cuotas, mora y provisión.
/// </summary>
/// <remarks>
/// Fineract redondea con el modo de la configuración del tenant (<c>fineract.tenant.config.rounding-mode</c>), cuyo
/// valor por defecto es 6, es decir <c>RoundingMode.HALF_EVEN</c>: redondeo bancario, el punto medio va al centavo par
/// (0,025 → 0,02 y 0,035 → 0,04). SICAFIN adopta ese mismo modo en un único lugar para que un cálculo dé el mismo
/// centavo que Fineract y para que interés, cargos e impuestos no discrepen por redondear cada uno a su manera.
/// No se llama a <c>Math.Round</c> con un modo propio en el resto del código: lo vigila una prueba de arquitectura.
/// </remarks>
public static class Redondeo
{
    /// <summary>Decimales de los importes en USD y de los porcentajes del sistema.</summary>
    public const int Decimales = 2;

    /// <summary>Redondeo bancario de Fineract (HALF_EVEN).</summary>
    public const MidpointRounding Modo = MidpointRounding.ToEven;

    public static decimal ADosDecimales(decimal valor) => Math.Round(valor, Decimales, Modo);
}
