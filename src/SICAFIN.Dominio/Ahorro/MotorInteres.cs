using SICAFIN.Dominio.Comun;


namespace SICAFIN.Dominio.Ahorro;

/// <summary>
/// Resultado del devengamiento diario de interés de ahorro expresado en millonésimas de centavo
/// (<c>1 centavo = 1_000_000</c> unidades) para conservar la fracción exacta y evitar sesgo de redondeo
/// diario al capitalizar (<c>SCRUM-59</c> CA-4, <c>SCRUM-60</c> CA-4).
/// </summary>
public sealed record DevengoDiarioCalculado(
    Dinero SaldoBase,
    Tasa TasaNominalAnual,
    int BaseDiasAnio,
    long InteresMillonesimasCentavo);

/// <summary>
/// Motor de cálculo de intereses de ahorro (<c>CU-D15.1</c>, <c>CU-D15.2</c>, <c>SCRUM-59</c>, <c>SCRUM-60</c>).
/// </summary>
public static class MotorInteres
{
    /// <summary>Factor de escala de fracción diaria: 1 centavo = 1 000 000 millonésimas de centavo.</summary>
    public const long EscalaFraccionCentavo = 1_000_000L;

    /// <summary>
    /// Calcula el interés diario exacto en millonésimas de centavo:
    /// <c>saldoCentavos × tasaMillonesimas ÷ baseDiasAnio</c> (Codificación JPRF L. I Cap. X Art. 45).
    /// </summary>
    public static Resultado<DevengoDiarioCalculado> DevengarDia(
        Dinero saldoBase,
        Tasa tasaNominalAnual,
        int baseDiasAnio)
    {
        if (saldoBase.Centavos < 0 || saldoBase.Centavos > Dinero.MaximoCentavos)
        {
            return Error.Funcional("E-AHO-DEVENGO-SALDO", "El saldo base para devengar interés debe ubicarse dentro del rango permitido y no ser negativo.");
        }

        if (tasaNominalAnual.Millonesimas < 0 || tasaNominalAnual.Millonesimas > Tasa.MaximoMillonesimas)
        {
            return Error.Funcional("E-AHO-DEVENGO-TASA", "La tasa anual para devengar interés debe ubicarse dentro del rango permitido y no ser negativa.");
        }

        if (baseDiasAnio <= 0)
        {
            return Error.Funcional("E-AHO-DEVENGO-BASE", "La base de días del año (BASE_DIAS_ANIO) debe ser mayor que cero.");
        }

        if (saldoBase.Centavos == 0 || tasaNominalAnual.Millonesimas == 0)
        {
            return new DevengoDiarioCalculado(saldoBase, tasaNominalAnual, baseDiasAnio, 0L);
        }

        // saldoCentavos * (tasaMillonesimas / 1_000_000) / baseDiasAnio * 1_000_000 = saldoCentavos * tasaMillonesimas / baseDiasAnio
        var numerador = (Int128)saldoBase.Centavos * tasaNominalAnual.Millonesimas;
        var fraccionEntera = (numerador + (baseDiasAnio / 2)) / baseDiasAnio;
        if (fraccionEntera > long.MaxValue)
        {
            return Error.Funcional("E-AHO-DEVENGO-DESBORDE", "El interés diario calculado supera el rango entero admitido.");
        }

        var interesFraccion = checked((long)fraccionEntera);
        return new DevengoDiarioCalculado(saldoBase, tasaNominalAnual, baseDiasAnio, interesFraccion);
    }

    /// <summary>
    /// Suma los devengamientos diarios en millonésimas de centavo y redondea al centavo con
    /// <see cref="MidpointRounding.AwayFromZero"/> al capitalizar (<c>SCRUM-59</c> CA-4, <c>SCRUM-60</c> CA-4).
    /// </summary>
    public static Resultado<Dinero> CapitalizarMes(IEnumerable<long> devengosMillonesimasCentavo)
    {
        ArgumentNullException.ThrowIfNull(devengosMillonesimasCentavo);

        Int128 acumulado = 0;
        foreach (var d in devengosMillonesimasCentavo)
        {
            if (d < 0)
            {
                return Error.Funcional("E-AHO-CAPITALIZACION-DEVENGO", "Un devengamiento diario no puede ser negativo.");
            }

            acumulado += d;
        }

        if (acumulado == 0)
        {
            return Dinero.Cero;
        }

        var centavosEntero = (acumulado + (EscalaFraccionCentavo / 2)) / EscalaFraccionCentavo;
        if (centavosEntero > Dinero.MaximoCentavos)
        {
            return Error.Funcional("E-AHO-CAPITALIZACION-DESBORDE", "El interés capitalizado supera el monto máximo permitido.");
        }

        var centavos = checked((long)centavosEntero);
        return Dinero.DeCentavos(centavos);
    }
}
