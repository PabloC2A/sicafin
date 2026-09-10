namespace SICAFIN.Domain.Contabilidad;

/// <summary>
/// Tipos de comprobante (equivale a CTIPOTRANSA del legacy: D/I/E).
/// </summary>
public enum TipoAsiento
{
    Diario = 1,
    Ingresos = 2,
    Egresos = 3
}
