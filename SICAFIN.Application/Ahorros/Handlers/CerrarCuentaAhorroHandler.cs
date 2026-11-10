using SICAFIN.Application.Common;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Ahorros.Handlers;

internal sealed class CerrarCuentaAhorroHandler(
    ICuentaAhorroRepositorio cuentas,
    ICargoCuentaAhorroRepositorio cargos,
    IGrupoImpuestoRepositorio impuestos,
    IAsientoRepositorio asientos,
    ICuentaContableRepositorio planCuentas,
    IPeriodoRepositorio periodos,
    IMapeoRolProductoRepositorio roles,
    ICierreContableRepositorio cierres,
    IUnitOfWork unitOfWork,
    IFechaOperativa fecha,
    IMedioPagoRepositorio? medios = null,
    ITurnoCajaRepositorio? turnos = null)
    : IManejadorComando<CerrarCuentaAhorro, Guid>
{
    public async Task<Resultado<Guid>> Handle(CerrarCuentaAhorro comando, CancellationToken ct)
    {
        var cuenta = await cuentas.ObtenerPorIdAsync(comando.CuentaId, ct);
        if (cuenta is null)
            return DomainError.NotFound("Cuenta de ahorro", comando.CuentaId);

        // El medio de pago y el turno se resuelven antes de mover nada, solo si se va a entregar el saldo.
        MedioPago? medio = null;
        TurnoCaja? turno = null;
        if (comando.RetirarSaldo)
        {
            if (medios is null || turnos is null || comando.MedioPagoId is not { } medioPagoId)
                return DomainError.Invalid("El medio de pago es obligatorio para entregar el saldo al cerrar la cuenta.");

            var ventanilla = await Ventanilla.ResolverAsync(medios, turnos, medioPagoId, comando.TurnoId,
                comando.UsuarioId, ct, comando.Referencia, comando.Banco);
            if (!ventanilla.EsExitoso)
                return Resultado<Guid>.Fallido(ventanilla.Errores);
            (medio, turno) = ventanilla.Valor;
        }

        // Los cargos vencidos sin cobrar se resuelven antes: una cuenta cerrada ya no entra al cobro de vencidos.
        var (vigentes, rechazo) = await CargosAlCerrar.RevisarAsync(cargos, cuenta, fecha.Hoy, ct);
        if (rechazo is not null)
            return rechazo;

        try
        {
            var usuarioId = comando.UsuarioId.Trim();

            // El interés causado hasta hoy se abona antes de cerrar: la cuenta cerrada no deja intereses en el pasivo.
            if (cuenta.EstaActiva)
            {
                var tramo = await new RetencionPorCuenta(impuestos).TramoAsync(cuenta, fecha.Hoy, ct);
                if (!tramo.EsExitoso)
                    return Resultado<Guid>.Fallido(tramo.Errores);

                var contexto = new ContabilizadorDeAhorro.Contexto(asientos, planCuentas, periodos, roles, cierres);
                var liquidado = await AbonoDeInteres.LiquidarHastaHoyAsync(
                    contexto, cuenta, fecha.Hoy, tramo.Valor, usuarioId, ct);
                if (!liquidado.EsExitoso)
                    return Resultado<Guid>.Fallido(liquidado.Errores);
            }

            // Entregar el saldo: un retiro por todo lo que hay (con el interés ya abonado), con su caja y su asiento.
            if (comando.RetirarSaldo && cuenta.Saldo > 0)
            {
                var retiro = cuenta.RetirarSaldoParaCerrar(
                    fecha.Hoy, usuarioId, turno?.Id, medio!.Id, comando.Referencia, comando.Banco);
                if (turno is not null)
                {
                    turno.RegistrarMovimiento(TipoMovimientoCaja.Salida, retiro.Monto, usuarioId,
                        $"Retiro del saldo al cerrar {cuenta.NumeroCuenta}", fechaValor: fecha.Hoy,
                        operacionId: retiro.OperacionId);
                    turnos!.Actualizar(turno);
                }

                var entregado = await ContabilizadorDeAhorro.AsentarAsync(
                    new(asientos, planCuentas, periodos, roles, cierres), cuenta,
                    ContabilizadorDeAhorro.DeMovimiento(retiro), medio!.Id, usuarioId,
                    $"Retiro del saldo al cerrar {cuenta.NumeroCuenta}", ct: ct);
                if (!entregado.EsExitoso)
                    return Resultado<Guid>.Fallido(entregado.Errores);
            }

            cuenta.Cerrar(fecha.Hoy, usuarioId);
            CargosAlCerrar.DarDeBaja(cargos, vigentes, fecha.Hoy, usuarioId);
            cuenta.EstablecerModificadoPor(usuarioId);
            cuentas.Actualizar(cuenta);
            await unitOfWork.GuardarCambiosAsync(ct);
            return cuenta.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
