using SICAFIN.Application.Contabilidad;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Ahorros.Handlers;

/// <summary>
/// Aplica un depósito a la libreta (movimiento, caja y asiento) sin confirmar la
/// unidad de trabajo. Lo comparten el depósito de ventanilla y la apertura con
/// depósito inicial, para que esta última sea UNA sola transacción.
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
        ICierreContableRepositorio cierres,
        DateOnly fecha,
        CancellationToken ct)
    {
        cuenta.Depositar(monto, usuarioId, turno?.Id, medio.Id, referencia, banco, fechaValor: fecha);
        cuenta.EstablecerModificadoPor(usuarioId);

        if (turno is not null)
        {
            turno.RegistrarMovimiento(TipoMovimientoCaja.Entrada, monto,
                usuarioId, $"Depósito {cuenta.NumeroCuenta}", fechaValor: fecha);
            turnos.Actualizar(turno);
        }

        // Con el candado de cierre contable de la agencia: una fecha cerrada no admite depósitos.
        return Contabilizador.ContabilizarConCierreAsync(
            asientos, planCuentas, periodos, mapeos, cierres, cuenta.SucursalId, cuenta.ProductoAhorroId,
            [new("DEAH", monto)],
            $"Depósito {cuenta.NumeroCuenta}", null,
            usuarioId, cuenta.Id, "DEAH", fecha, ct);
    }
}
