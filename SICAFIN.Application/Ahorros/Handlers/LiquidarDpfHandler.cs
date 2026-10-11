using SICAFIN.Application.Common;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Contabilidad;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Ahorros.Handlers;

internal sealed class LiquidarDpfHandler(
    ICuentaAhorroRepositorio cuentas,
    IMedioPagoRepositorio medios,
    ITurnoCajaRepositorio turnos,
    IGrupoImpuestoRepositorio impuestos,
    IAsientoRepositorio asientos,
    ICuentaContableRepositorio planCuentas,
    IPeriodoRepositorio periodos,
    IMapeoContableRepositorio mapeos,
    ICierreContableRepositorio cierres,
    ICargoCuentaAhorroRepositorio cargosCuenta,
    IUnitOfWork unitOfWork,
    IFechaOperativa fecha)
    : IManejadorComando<LiquidarDpf, decimal>
{
    public async Task<Resultado<decimal>> Handle(LiquidarDpf comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var cuenta = await cuentas.ObtenerPorIdAsync(comando.CuentaId, ct);
        if (cuenta is null)
            return DomainError.NotFound("Cuenta de ahorro", comando.CuentaId);
        if (!cuenta.EstaActiva)
            return DomainError.BusinessRule("La cuenta está cerrada.");
        if (!cuenta.EsPlazoFijo)
            return DomainError.BusinessRule("La cuenta no es un depósito a plazo fijo.");

        var hoy = fecha.Hoy;
        if (!cuenta.EstaVencida(hoy))
            return DomainError.BusinessRule(
                $"El depósito vence el {cuenta.FechaVencimiento:dd/MM/yyyy}; aún no se puede liquidar.");

        // Un cargo vencido sin cobrar se cobra o se exonera antes: la cuenta liquidada ya no entra al cobro de vencidos.
        var (vigentes, rechazo) = await CargosAlCerrar.RevisarAsync(cargosCuenta, cuenta, hoy, ct);
        if (rechazo is not null)
            return Resultado<decimal>.Fallido(rechazo);

        var ventanilla = await Ventanilla.ResolverAsync(medios, turnos,
            comando.MedioPagoId, comando.TurnoId, comando.UsuarioId, ct, comando.Referencia, comando.Banco);
        if (!ventanilla.EsExitoso)
            return Resultado<decimal>.Fallido(ventanilla.Errores);
        var (medio, turno) = ventanilla.Valor;

        try
        {
            var usuarioId = comando.UsuarioId.Trim();

            // Interés pendiente hasta hoy, con retención SRI.
            var dias = hoy.DayNumber - cuenta.FechaUltimoInteres.DayNumber;
            if (dias > 0)
            {
                var tramo = await new RetencionPorCuenta(impuestos).TramoAsync(cuenta, hoy, ct);
                if (!tramo.EsExitoso)
                    return Resultado<decimal>.Fallido(tramo.Errores);

                try
                {
                    var calculo = CapitalizadorInteres.Aplicar(cuenta, dias, tramo.Valor, hoy, usuarioId);
                    cuentas.Actualizar(cuenta);

                    var grupoInteres = Guid.CreateVersion7();
                    var ok = await Contabilizador.ContabilizarConCierreAsync(
                        asientos, planCuentas, periodos, mapeos, cierres, cuenta.SucursalId,
                        cuenta.ProductoAhorroId, [new("INAH", calculo.Bruto)],
                        $"Interés DPF {cuenta.NumeroCuenta}", null,
                        usuarioId, cuenta.Id, "INAH", hoy, ct,
                        grupoTransaccionId: grupoInteres);
                    if (!ok.EsExitoso)
                        return Resultado<decimal>.Fallido(ok.Errores);

                    if (calculo.Retencion > 0)
                    {
                        var ret = await Contabilizador.ContabilizarConCierreAsync(
                            asientos, planCuentas, periodos, mapeos, cierres, cuenta.SucursalId,
                            cuenta.ProductoAhorroId, [new("RTAH", calculo.Retencion)],
                            $"Retención DPF {cuenta.NumeroCuenta}", null,
                            usuarioId, cuenta.Id, "RTAH", hoy, ct,
                            grupoTransaccionId: grupoInteres);
                        if (!ret.EsExitoso)
                            return Resultado<decimal>.Fallido(ret.Errores);
                    }
                }
                catch (DomainException)
                {
                    // Sin interés por capitalizar: se liquida el capital.
                }
            }

            var total = cuenta.Saldo;
            if (total <= 0)
                return DomainError.BusinessRule("La cuenta no tiene saldo por liquidar.");

            cuenta.Retirar(total, usuarioId, turno?.Id, medio.Id,
                comando.Referencia, comando.Banco, fechaValor: hoy, fechaHoy: hoy);
            cuenta.Cerrar(usuarioId);
            CargosAlCerrar.DarDeBaja(cargosCuenta, vigentes, hoy, usuarioId);
            cuenta.EstablecerModificadoPor(usuarioId);
            cuentas.Actualizar(cuenta);

            turno?.RegistrarMovimiento(TipoMovimientoCaja.Salida, total,
                usuarioId, $"Liquidación DPF {cuenta.NumeroCuenta}", fechaValor: hoy);
            if (turno is not null)
                turnos.Actualizar(turno);

            var contabilizado = await Contabilizador.ContabilizarConCierreAsync(
                asientos, planCuentas, periodos, mapeos, cierres, cuenta.SucursalId, cuenta.ProductoAhorroId,
                [new("REAH", total)],
                $"Liquidación DPF {cuenta.NumeroCuenta}", null,
                usuarioId, cuenta.Id, "REAH", hoy, ct);
            if (!contabilizado.EsExitoso)
                return Resultado<decimal>.Fallido(contabilizado.Errores);

            await unitOfWork.GuardarCambiosAsync(ct);
            return total;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
