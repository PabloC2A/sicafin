namespace SICAFIN.Domain.Ahorros;

/// <summary>
/// Interés simple para capitalización mensual (equiv. DAILY_BALANCE con
/// 365 días de Fineract, aplicado sobre el saldo al corte).
/// </summary>
public static class CalculadoraInteres
{
    public static decimal InteresPeriodo(decimal saldo, decimal tasaAnual, int dias)
    {
        if (saldo < 0)
            throw new Common.DomainException("El saldo no puede ser negativo.");
        if (tasaAnual < 0)
            throw new Common.DomainException("La tasa no puede ser negativa.");
        if (dias < 0)
            throw new Common.DomainException("Los días no pueden ser negativos.");

        return Math.Round(saldo * tasaAnual / 100m / 365m * dias, 2, MidpointRounding.AwayFromZero);
    }
}
