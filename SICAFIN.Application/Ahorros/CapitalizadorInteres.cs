using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;

namespace SICAFIN.Application.Ahorros;

/// <summary>
/// Capitalización con retención SRI (Strategy compartida entre el caso
/// unitario y el masivo): calcula bruto base 365, retiene el tramo vigente
/// y deja la cuenta con el neto. Pura coordinación de dominio, sin BD.
/// </summary>
internal static class CapitalizadorInteres
{
    public sealed record Calculo(decimal Bruto, decimal Retencion)
    {
        public decimal Neto => Bruto - Retencion;
    }

    public static Calculo Calcular(CuentaAhorro cuenta, int dias, TramoImpuesto? tramo)
    {
        if (dias <= 0)
            throw new DomainException("Los días deben ser mayores a cero.");
        var bruto = CalculadoraInteres.InteresPeriodo(cuenta.Saldo, cuenta.TasaPactada, dias);
        if (bruto <= 0)
            throw new DomainException("No hay interés por capitalizar.");
        var retencion = tramo is null ? 0m : Math.Round(bruto * tramo.Porcentaje / 100m, 2);
        return new Calculo(bruto, retencion);
    }

    public static Calculo Aplicar(CuentaAhorro cuenta, int dias, TramoImpuesto? tramo, DateOnly corte, string usuarioId, DateOnly? fechaValor = null)
    {
        var calculo = Calcular(cuenta, dias, tramo);
        cuenta.AplicarInteres(calculo.Bruto, corte, usuarioId, fechaValor: fechaValor ?? corte);
        if (calculo.Retencion > 0)
            cuenta.AplicarRetencion(calculo.Retencion, usuarioId, fechaValor: fechaValor ?? corte);
        cuenta.EstablecerModificadoPor(usuarioId.Trim());
        return calculo;
    }
}
