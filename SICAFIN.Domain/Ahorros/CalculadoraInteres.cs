using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Ahorros;

/// <summary>
/// Interés simple de un período: saldo × tasa anual / 365 × días, redondeado como Fineract. Parte del saldo al corte y
/// de una cantidad de días común, que es el cálculo heredado del legacy: no es el saldo de cierre de cada día de
/// Fineract (fase 6), así que un depósito de la víspera gana el período completo.
/// </summary>
public static class CalculadoraInteres
{
    public static decimal InteresPeriodo(decimal saldo, decimal tasaAnual, int dias)
    {
        if (saldo < 0)
            throw new DomainException("El saldo no puede ser negativo.");
        if (tasaAnual < 0)
            throw new DomainException("La tasa no puede ser negativa.");
        if (dias < 0)
            throw new DomainException("Los días no pueden ser negativos.");

        return Redondeo.ADosDecimales(saldo * tasaAnual / 100m / 365m * dias);
    }
}
