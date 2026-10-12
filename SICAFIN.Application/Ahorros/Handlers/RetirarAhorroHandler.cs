using SICAFIN.Application.Common;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Contabilidad;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Ahorros.Handlers;

internal sealed class RetirarAhorroHandler(
    ICuentaAhorroRepositorio cuentas,
    IMedioPagoRepositorio medios,
    ITurnoCajaRepositorio turnos,
    IAsientoRepositorio asientos,
    ICuentaContableRepositorio planCuentas,
    IPeriodoRepositorio periodos,
    IMapeoContableRepositorio mapeos,
    IMapeoRolProductoRepositorio roles,
    ICargoRepositorio catalogoCargos,
    ICargoCuentaAhorroRepositorio cargosCuenta,
    ICierreContableRepositorio cierres,
    IUnitOfWork unitOfWork,
    IFechaOperativa fecha)
    : IManejadorComando<RetirarAhorro, Guid>
{
    public async Task<Resultado<Guid>> Handle(RetirarAhorro comando, CancellationToken ct)
    {
        var cuenta = await cuentas.ObtenerPorIdAsync(comando.CuentaId, ct);
        if (cuenta is null)
            return DomainError.NotFound("Cuenta de ahorro", comando.CuentaId);

        var ventanilla = await Ventanilla.ResolverAsync(medios, turnos,
            comando.MedioPagoId, comando.TurnoId, comando.UsuarioId, ct, comando.Referencia, comando.Banco);
        if (!ventanilla.EsExitoso)
            return Resultado<Guid>.Fallido(ventanilla.Errores);
        var (medio, turno) = ventanilla.Valor;

        try
        {
            // Comisiones de retiro (WITHDRAWAL_FEE): se calculan antes de mover nada, porque el saldo disponible (saldo
            // menos el piso) debe cubrir el retiro y su comisión. Una comisión porcentual que redondea a cero no se cobra.
            var comisiones = new List<(CargoCuentaAhorro Cargo, decimal Monto)>();
            foreach (var cargo in await cargosCuenta.ListarActivosAsync(cuenta.Id, MomentoCargo.Retiro, ct))
            {
                var comision = cargo.CalcularComisionPorEvento(comando.Monto);
                if (comision > 0)
                    comisiones.Add((cargo, comision));
            }

            var totalComisiones = comisiones.Sum(x => x.Monto);
            if (totalComisiones > 0 && cuenta.SaldoDisponible < comando.Monto + totalComisiones)
                return DomainError.BusinessRule(
                    $"El saldo disponible (${Math.Max(cuenta.SaldoDisponible, 0m):N2}) no cubre el retiro de " +
                    $"${comando.Monto:N2} más las comisiones de retiro (${totalComisiones:N2}).");

            var renglon = cuenta.Retirar(comando.Monto, fecha.Hoy, comando.UsuarioId.Trim(), turno?.Id, medio.Id,
                comando.Referencia, comando.Banco);
            cuenta.EstablecerModificadoPor(comando.UsuarioId.Trim());
            cuentas.Actualizar(cuenta);

            turno?.RegistrarMovimiento(TipoMovimientoCaja.Salida, comando.Monto,
                comando.UsuarioId.Trim(), $"Retiro {cuenta.NumeroCuenta}", fechaValor: fecha.Hoy);
            if (turno is not null)
                turnos.Actualizar(turno);

            // Con el candado de cierre contable, como la comisión que se asienta en la misma operación: el día cerrado
            // rechaza el retiro completo y no solo cuando la cuenta tiene comisión.
            var contabilizado = await ContabilizadorDeAhorro.AsentarAsync(
                new(asientos, planCuentas, periodos, mapeos, roles, cierres), cuenta,
                ContabilizadorDeAhorro.DeMovimiento(renglon), medio.Id, comando.UsuarioId.Trim(),
                $"Retiro {cuenta.NumeroCuenta}", ct: ct);
            if (!contabilizado.EsExitoso)
                return Resultado<Guid>.Fallido(contabilizado.Errores);

            var contexto = new ContextoCobroCargo(
                cuentas, cargosCuenta, catalogoCargos, asientos, planCuentas, periodos, mapeos, roles, cierres);
            foreach (var (cargo, monto) in comisiones)
            {
                var cobro = await CobroCargoAhorro.CobrarAsync(
                    contexto, cuenta, cargo, monto, comando.UsuarioId.Trim(), fecha.Hoy, ct);
                if (!cobro.EsExitoso)
                    return Resultado<Guid>.Fallido(cobro.Errores);
            }

            await unitOfWork.GuardarCambiosAsync(ct);
            return cuenta.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
