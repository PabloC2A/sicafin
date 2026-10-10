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

    /// <summary>
    /// ¿La cuenta generaría interés en el período? Las que no (sin saldo, sin tasa o redondeo a cero) no retienen nada
    /// y no hace falta validar su configuración de retención para capitalizar el resto.
    /// </summary>
    public static bool GeneraInteres(CuentaAhorro cuenta, int dias) =>
        dias > 0
        && cuenta.Saldo > 0
        && cuenta.TasaPactada > 0
        && CalculadoraInteres.InteresPeriodo(cuenta.Saldo, cuenta.TasaPactada, dias) > 0;

    public static Calculo Calcular(CuentaAhorro cuenta, int dias, TramoImpuesto? tramo)
    {
        if (dias <= 0)
            throw new DomainException("Los días deben ser mayores a cero.");
        var bruto = CalculadoraInteres.InteresPeriodo(cuenta.Saldo, cuenta.TasaPactada, dias);
        if (bruto <= 0)
            throw new DomainException("No hay interés por capitalizar.");
        var retencion = tramo?.CalcularImpuesto(bruto) ?? 0m;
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
