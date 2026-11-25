using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.Estrategias;

/// <summary>Cuota calculada dentro de una tabla de amortización de crédito.</summary>
public sealed record CuotaAmortizacion(
    int Numero,
    DateOnly FechaVencimiento,
    Dinero Capital,
    Dinero Interes,
    Dinero CuotaTotal,
    Dinero SaldoPosterior);

/// <summary>
/// Estrategia de dominio para calcular tablas de amortización (método francés o alemán; U-01 CA-3).
/// </summary>
public interface IMetodoAmortizacion
{
    /// <summary>Genera la tabla de amortización completa usando montos y tasas enteras del dominio.</summary>
    IReadOnlyList<CuotaAmortizacion> GenerarTabla(Dinero monto, Tasa tasaAnual, int cuotas, DateOnly fechaInicio, int baseDias);
}
