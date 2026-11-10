using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Ahorros;

/// <summary>
/// Abandona la cuenta dormida: abona el interés causado hasta hoy, pasa el saldo al pasivo por cuentas inactivas, cierra
/// la cuenta y da de baja sus cargos vigentes. Es una sola secuencia dentro de la unidad de trabajo de quien llama.
/// La usan el lote nocturno y la acción puntual sobre una cuenta.
/// </summary>
internal static class AbandonoDeCuentaAhorro
{
    public static async Task<Resultado<int>> AbandonarAsync(
        ContabilizadorDeAhorro.Contexto contexto,
        RetencionPorCuenta retencion,
        ICargoCuentaAhorroRepositorio cargosCuenta,
        CuentaAhorro cuenta,
        string usuario,
        DateOnly hoy,
        CancellationToken ct)
    {
        var tramo = await retencion.TramoAsync(cuenta, hoy, ct);
        if (!tramo.EsExitoso)
            return Resultado<int>.Fallido(tramo.Errores);

        var vigentes = await cargosCuenta.ListarActivosAsync(cuenta.Id, null, ct);
        var liquidado = await AbonoDeInteres.LiquidarHastaHoyAsync(contexto, cuenta, hoy, tramo.Valor, usuario, ct);
        if (!liquidado.EsExitoso)
            return Resultado<int>.Fallido(liquidado.Errores);

        var movimiento = cuenta.Abandonar(hoy, usuario);
        if (movimiento is not null)
        {
            var asentado = await ContabilizadorDeAhorro.AsentarAsync(
                contexto, cuenta, ContabilizadorDeAhorro.DeMovimiento(movimiento), MapeoRolProducto.CanalPorDefecto,
                usuario, $"Abandono {cuenta.NumeroCuenta}", ct: ct);
            if (!asentado.EsExitoso)
                return Resultado<int>.Fallido(asentado.Errores);
        }

        CargosAlCerrar.DarDeBaja(cargosCuenta, vigentes, hoy, usuario);
        return 1;
    }
}
