using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Creditos;

/// <summary>
/// Tabla de amortización francesa (cuota fija, tasa mensual nominal,
/// equiv. al crédito francés del legacy con TIPO_TRA y tasa mensual).
/// </summary>
public static class CalculadoraCredito
{
    public sealed record LineaTabla(int Numero, decimal Capital, decimal Interes)
    {
        public decimal Total => Capital + Interes;
    }

    /// <summary>Cuota fija en decimal puro (sin double): la potencia entera
    /// se calcula por multiplicación y el redondeo es el único del sistema (<see cref="Redondeo"/>).</summary>
    public static decimal CuotaMensual(decimal monto, decimal tasaAnual, int cuotas)
    {
        if (monto <= 0)
            throw new DomainException("El monto debe ser mayor a cero.");
        if (cuotas <= 0)
            throw new DomainException("El número de cuotas debe ser mayor a cero.");
        if (tasaAnual < 0)
            throw new DomainException("La tasa no puede ser negativa.");

        if (tasaAnual == 0)
            return Redondeo.ADosDecimales(monto / cuotas);

        var i = tasaAnual / 12m / 100m;
        var factor = Potencia(1 + i, cuotas);
        return Redondeo.ADosDecimales(monto * (i * factor / (factor - 1)));
    }

    private static decimal Potencia(decimal @base, int exponente)
    {
        var resultado = 1m;
        for (var n = 0; n < exponente; n++)
            resultado *= @base;
        return resultado;
    }

    /// <summary>
    /// Genera las líneas capital/interés. La última cuota paga el saldo real:
    /// el interés es el devengado (nunca inventado) y el capital absorbe el
    /// redondeo, así el capital suma exactamente el monto.
    /// </summary>
    public static IReadOnlyList<LineaTabla> TablaFrancesa(decimal monto, decimal tasaAnual, int cuotas)
    {
        var fija = CuotaMensual(monto, tasaAnual, cuotas);
        var i = tasaAnual / 12m / 100m;
        var saldo = monto;
        var lineas = new List<LineaTabla>(cuotas);

        for (var n = 1; n <= cuotas; n++)
        {
            var interes = Redondeo.ADosDecimales(saldo * i);
            decimal capital;
            if (n < cuotas)
            {
                capital = Math.Min(saldo, Math.Max(0, fija - interes));
            }
            else
            {
                capital = Math.Max(0, saldo);
            }
            lineas.Add(new LineaTabla(n, capital, interes));
            saldo -= capital;
        }

        return lineas.AsReadOnly();
    }

    public sealed record LineaConVencimiento(int Numero, DateOnly Vencimiento, decimal Capital, decimal Interes)
    {
        public decimal Total => Capital + Interes;
    }

    /// <summary>
    /// Tabla con fecha valor ajustada a día hábil de la caja (equiv.
    /// WorkingDays + Holiday reschedule de Fineract, simplificado): si el
    /// vencimiento cae en día inhábil y trasladar=true, corre al siguiente
    /// día hábil. Sin calendario, equivale a fechaBase.AddMonths(n).
    /// </summary>
    public static IReadOnlyList<LineaConVencimiento> TablaFrancesaConVencimientos(
        decimal monto,
        decimal tasaAnual,
        int cuotas,
        DateOnly fechaBase,
        Func<DateOnly, bool>? esInhabil = null,
        bool trasladar = true,
        Func<DateOnly, DateOnly?>? trasladoEspecifico = null)
    {
        var lineas = TablaFrancesa(monto, tasaAnual, cuotas);
        var resultado = new List<LineaConVencimiento>(cuotas);
        foreach (var l in lineas)
        {
            var venc = fechaBase.AddMonths(l.Numero);
            if (trasladar && esInhabil is not null)
            {
                var guard = 0;
                while (esInhabil(venc) && guard++ < 30)
                {
                    var directo = trasladoEspecifico?.Invoke(venc);
                    if (directo.HasValue && directo.Value > venc)
                        venc = directo.Value;
                    else
                        venc = venc.AddDays(1);
                }
            }
            resultado.Add(new LineaConVencimiento(l.Numero, venc, l.Capital, l.Interes));
        }
        return resultado.AsReadOnly();
    }
}
