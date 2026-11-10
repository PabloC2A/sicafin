using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;

namespace SICAFIN.Application.Ahorros;

/// <summary>
/// Liquida el interés de una cuenta hasta hoy fuera de su periodo: la capitalización manual, el vencimiento del DPF y el
/// cierre de la cuenta. Es la misma secuencia que el lote nocturno (devengar, abonar y asentar ambos), para que nada se
/// pague sin pasar por el pasivo de intereses causados.
/// </summary>
internal static class AbonoDeInteres
{
    /// <summary>
    /// Devenga hasta ayer y abona lo causado hasta ese corte, con la fecha de hoy. Devuelve el abono (con su retención) o
    /// null si no hay nada que abonar: sin saldo, sin tasa o ya abonado. Se corta en ayer por la misma razón que el lote: el
    /// saldo de hoy todavía puede cambiar.
    /// </summary>
    public static async Task<Resultado<CapitalizadorInteres.Capitalizacion?>> LiquidarHastaHoyAsync(
        ContabilizadorDeAhorro.Contexto contexto,
        CuentaAhorro cuenta,
        DateOnly hoy,
        TramoImpuesto? tramo,
        string usuarioId,
        CancellationToken ct)
    {
        var corte = hoy.AddDays(-1);
        var devengo = cuenta.Devengar(corte);
        var asientoDevengo = await ContabilizadorDeAhorro.AsentarDevengoAsync(
            contexto, cuenta, devengo, hoy, usuarioId, $"Devengo {cuenta.NumeroCuenta}", ct);
        if (!asientoDevengo.EsExitoso)
            return Resultado<CapitalizadorInteres.Capitalizacion?>.Fallido(asientoDevengo.Errores);

        if (corte <= cuenta.FechaUltimoInteres)
            return (CapitalizadorInteres.Capitalizacion?)null;

        var capitalizacion = CapitalizadorInteres.Abonar(cuenta, corte, hoy, tramo, usuarioId);
        if (capitalizacion is null)
            return (CapitalizadorInteres.Capitalizacion?)null;

        var asientoAbono = await ContabilizadorDeAhorro.AsentarCapitalizacionAsync(
            contexto, cuenta, capitalizacion, tramo, usuarioId,
            $"Interés {cuenta.NumeroCuenta}", $"Retención {cuenta.NumeroCuenta}", ct);
        if (!asientoAbono.EsExitoso)
            return Resultado<CapitalizadorInteres.Capitalizacion?>.Fallido(asientoAbono.Errores);

        return capitalizacion;
    }
}
