using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;

namespace SICAFIN.Application.Ahorros;

/// <summary>
/// Abono del interés con retención SRI (Strategy compartida por el lote nocturno, el cierre de la cuenta, la liquidación
/// del DPF y la capitalización manual). El interés que se abona es el que la cuenta ya devengó día a día: el abono lo paga,
/// no lo vuelve a calcular. La retención se calcula sobre ese bruto con el tramo vigente, y el interés y su retención
/// comparten operación para que el asiento los una. Pura coordinación de dominio, sin BD.
/// </summary>
internal static class CapitalizadorInteres
{
    public sealed record Calculo(decimal Bruto, decimal Retencion)
    {
        public decimal Neto => Bruto - Retencion;
    }

    /// <summary>Interés abonado y, si hay, su retención. Los dos renglones comparten operación y así el asiento los une.</summary>
    public sealed record Capitalizacion(Calculo Calculo, MovimientoAhorro Interes, MovimientoAhorro? Retencion);

    /// <summary>
    /// Abona el interés causado hasta <paramref name="corte"/> y su retención, con la fecha de la corrida. Devuelve null si no
    /// hay interés que abonar; el corte avanza de todos modos.
    /// </summary>
    public static Capitalizacion? Abonar(
        CuentaAhorro cuenta, DateOnly corte, DateOnly fechaAbono, TramoImpuesto? tramo, string usuarioId)
    {
        var bruto = Redondeo.ADosDecimales(cuenta.InteresCausado);
        var retencion = bruto > 0 ? tramo?.CalcularImpuesto(bruto) ?? 0m : 0m;

        var operacionId = Guid.CreateVersion7();
        var interes = cuenta.Abonar(corte, fechaAbono, usuarioId, operacionId);
        if (interes is null)
            return null;

        var movimientoRetencion = retencion > 0
            ? cuenta.AplicarRetencion(retencion, fechaAbono, usuarioId, operacionId)
            : null;
        cuenta.EstablecerModificadoPor(usuarioId.Trim());
        return new Capitalizacion(new Calculo(bruto, retencion), interes, movimientoRetencion);
    }
}
