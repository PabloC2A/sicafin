using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.CreditoYCobranza;

/// <summary>Recargos multiplicativos de mora vigentes por tramo de días de retraso (<c>DEC-50</c>, JPRF Art. 37).</summary>
public sealed record RecargosMoraVigentes(
    long Recargo1A15Centesimas,
    long Recargo16A30Centesimas,
    long Recargo31A60Centesimas,
    long RecargoMas60Centesimas);

/// <summary>Resultado del cálculo de mora acumulada para una cuota vencida (<c>CU-D15.3</c>, <c>SCRUM-75</c>).</summary>
public sealed record CalculoMoraCuota(
    Dinero CapitalVencido,
    int DiasRetraso,
    long RecargoAplicadoCentesimas,
    long TasaMoraAnualMillonesimas,
    Dinero MoraAcumulada);

/// <summary>
/// Motor de cálculo de interés de mora multiplicativo solo sobre capital vencido y sin anatocismo
/// (Codificación JPRF Libro I, Título I, Cap. XI, Art. 37; COMYF Art. 130; <c>DEC-50</c>; <c>SCRUM-75</c>).
/// </summary>
public static class MotorMora
{
    private const long BasePorcentajeCentesimas = 10_000L;
    private const long BaseTasaMillonesimas = 1_000_000L;

    /// <summary>Devuelve el recargo en centésimas de porcentaje según el tramo de días de retraso.</summary>
    public static long ObtenerRecargoCentesimas(int diasRetraso, RecargosMoraVigentes recargos)
    {
        ArgumentNullException.ThrowIfNull(recargos);
        return diasRetraso switch
        {
            <= 0 => 0L,
            <= 15 => recargos.Recargo1A15Centesimas,
            <= 30 => recargos.Recargo16A30Centesimas,
            <= 60 => recargos.Recargo31A60Centesimas,
            _ => recargos.RecargoMas60Centesimas,
        };
    }

    /// <summary>
    /// Calcula el interés de mora acumulado de una cuota:
    /// <c>capitalVencido × tasaNominalAnual × (1 + recargoTramo) × diasRetraso ÷ baseDiasAnio</c>,
    /// redondeado al centavo (<see cref="MidpointRounding.AwayFromZero"/>).
    /// </summary>
    public static Resultado<CalculoMoraCuota> CalcularMoraAcumulada(
        Dinero capitalVencido,
        Tasa tasaNominalAnual,
        int diasRetraso,
        int baseDiasAnio,
        RecargosMoraVigentes recargos)
    {
        ArgumentNullException.ThrowIfNull(recargos);

        if (capitalVencido.Centavos < 0)
        {
            return Error.Funcional("E-CRE-MORA-CAPITAL", "El capital vencido no puede ser negativo.");
        }

        if (tasaNominalAnual.Millonesimas <= 0)
        {
            return Error.Funcional("E-CRE-MORA-TASA", "La tasa nominal anual del crédito debe ser positiva.");
        }

        if (baseDiasAnio <= 0)
        {
            return Error.Funcional("E-CRE-MORA-BASE", "La base de días del año debe ser mayor que cero.");
        }

        if (diasRetraso <= 0 || capitalVencido.Centavos == 0)
        {
            return new CalculoMoraCuota(capitalVencido, Math.Max(0, diasRetraso), 0L, tasaNominalAnual.Millonesimas, Dinero.Cero);
        }

        var recargoCentesimas = ObtenerRecargoCentesimas(diasRetraso, recargos);
        if (recargoCentesimas < 0)
        {
            return Error.Funcional("E-CRE-MORA-RECARGO", "El recargo de mora vigente no puede ser negativo.");
        }

        // Recargo multiplicativo: tasaMora = tasaNominal * (10000 + recargoCentesimas) / 10000
        var factorMultiplicativo = (Int128)BasePorcentajeCentesimas + recargoCentesimas;
        var tasaMoraEntera = ((Int128)tasaNominalAnual.Millonesimas * factorMultiplicativo + (BasePorcentajeCentesimas / 2)) / BasePorcentajeCentesimas;
        if (tasaMoraEntera > long.MaxValue)
        {
            return Error.Funcional("E-CRE-MORA-DESBORDE", "La tasa de mora calculada excede el rango permitido.");
        }

        var tasaMoraMillonesimas = checked((long)tasaMoraEntera);

        // mora = capitalVencido * tasaNominal * (10000 + recargo) * diasRetraso / (10000 * 1_000_000 * baseDiasAnio)
        var numerador = (Int128)capitalVencido.Centavos * tasaNominalAnual.Millonesimas * factorMultiplicativo * diasRetraso;
        var denominador = (Int128)BasePorcentajeCentesimas * BaseTasaMillonesimas * baseDiasAnio;
        var moraEntera = (numerador + (denominador / 2)) / denominador;
        if (moraEntera > Dinero.MaximoCentavos)
        {
            return Error.Funcional("E-CRE-MORA-DESBORDE", "El interés de mora calculado excede el monto máximo permitido.");
        }

        var moraCentavos = checked((long)moraEntera);

        return new CalculoMoraCuota(
            capitalVencido,
            diasRetraso,
            recargoCentesimas,
            tasaMoraMillonesimas,
            Dinero.DeCentavos(moraCentavos));
    }
}
