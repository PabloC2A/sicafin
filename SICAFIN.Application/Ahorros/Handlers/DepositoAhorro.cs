using SICAFIN.Application.Contabilidad;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Ahorros.Handlers;

/// <summary>
/// Aplica un depósito a la libreta (movimiento, caja y asiento) sin confirmar la unidad de trabajo. Lo comparten el depósito
/// de ventanilla y la apertura con depósito inicial, para que esta última sea UNA sola transacción. El asiento sale por rol:
/// los fondos son los del canal del medio de pago.
/// </summary>
internal static class DepositoAhorro
{
    public static Task<Resultado<int?>> AplicarAsync(
        CuentaAhorro cuenta,
        decimal monto,
        MedioPago medio,
        TurnoCaja? turno,
        string? referencia,
        string? banco,
        string usuarioId,
        ITurnoCajaRepositorio turnos,
        IAsientoRepositorio asientos,
        ICuentaContableRepositorio planCuentas,
        IPeriodoRepositorio periodos,
        IMapeoContableRepositorio mapeos,
        IMapeoRolProductoRepositorio roles,
        ICierreContableRepositorio cierres,
        DateOnly fecha,
        CancellationToken ct)
    {
        var renglon = cuenta.Depositar(monto, fecha, usuarioId, turno?.Id, medio.Id, referencia, banco);
        cuenta.EstablecerModificadoPor(usuarioId);

        if (turno is not null)
        {
            turno.RegistrarMovimiento(TipoMovimientoCaja.Entrada, monto,
                usuarioId, $"Depósito {cuenta.NumeroCuenta}", fechaValor: fecha);
            turnos.Actualizar(turno);
        }

        // Con el candado de cierre contable de la agencia: una fecha cerrada no admite depósitos.
        var contexto = new ContabilizadorDeAhorro.Contexto(asientos, planCuentas, periodos, mapeos, roles, cierres);
        return ContabilizadorDeAhorro.AsentarAsync(
            contexto, cuenta, ContabilizadorDeAhorro.DeMovimiento(renglon), medio.Id,
            usuarioId, $"Depósito {cuenta.NumeroCuenta}", ct: ct);
    }
}
