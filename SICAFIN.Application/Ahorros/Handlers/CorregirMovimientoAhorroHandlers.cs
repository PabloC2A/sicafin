using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Common;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Ahorros.Handlers;

/// <summary>
/// Deshace un movimiento de ventanilla: el movimiento de reverso, el efectivo en el turno donde se hizo y el asiento
/// inverso, sin confirmar la unidad de trabajo. Lo comparten deshacer y ajustar.
/// </summary>
internal static class CorreccionDeMovimiento
{
    /// <summary>
    /// El turno donde se movió el efectivo del movimiento. Corregir efectivo exige que ese turno siga abierto y sea del
    /// mismo cajero: un turno cerrado es inmutable, como un período cerrado. Sin turno (otro medio de pago) no hay caja.
    /// </summary>
    public static async Task<Resultado<TurnoCaja?>> TurnoDelMovimientoAsync(
        ITurnoCajaRepositorio turnos, MovimientoAhorro original, string usuarioId, CancellationToken ct)
    {
        if (original.TurnoId is not { } turnoId)
            return (TurnoCaja?)null;

        var turno = await turnos.ObtenerPorIdAsync(turnoId, ct);
        if (turno is null)
            return DomainError.NotFound("Turno", turnoId);
        if (!turno.EstaAbierto)
            return DomainError.BusinessRule(
                "El turno donde se hizo el movimiento ya está cerrado; corríjalo con una operación compensatoria.");
        if (!turno.PerteneceA(usuarioId))
            return DomainError.Forbidden("El turno donde se hizo el movimiento pertenece a otro cajero.");

        return turno;
    }

    public static async Task<Resultado<MovimientoAhorro>> DeshacerAsync(
        ContextoRetiro c,
        CuentaAhorro cuenta,
        MovimientoAhorro original,
        TurnoCaja? turno,
        string motivo,
        string usuarioId,
        DateOnly fecha,
        CancellationToken ct)
    {
        var reverso = cuenta.Deshacer(original.Id, fecha, usuarioId, motivo);
        cuenta.EstablecerModificadoPor(usuarioId);
        c.Cuentas.Actualizar(cuenta);

        // El efectivo vuelve al sentido contrario: deshacer un depósito saca el dinero de la caja y deshacer un retiro
        // lo devuelve. Si la caja ya no tiene con qué (el cajero lo entregó), el turno lo rechaza.
        if (turno is not null)
        {
            var tipoCaja = original.Tipo == TipoMovimientoAhorro.Deposito
                ? TipoMovimientoCaja.Salida
                : TipoMovimientoCaja.Entrada;
            turno.RegistrarMovimiento(tipoCaja, original.Monto, usuarioId,
                $"Reverso {(original.Tipo == TipoMovimientoAhorro.Deposito ? "depósito" : "retiro")} {cuenta.NumeroCuenta}",
                fechaValor: fecha, operacionId: reverso.OperacionId);
            c.Turnos.Actualizar(turno);
        }

        var contabilizado = await ContabilizadorDeAhorro.AsentarAsync(
            new(c.Asientos, c.Plan, c.Periodos, c.Roles, c.Cierres), cuenta,
            ContabilizadorDeAhorro.DeMovimiento(reverso), original.MedioPagoId ?? MapeoRolProducto.CanalPorDefecto,
            usuarioId, $"Reverso movimiento {cuenta.NumeroCuenta}: {motivo.Trim()}", ct: ct);
        if (!contabilizado.EsExitoso)
            return Resultado<MovimientoAhorro>.Fallido(contabilizado.Errores);

        return reverso;
    }
}

internal sealed class DeshacerMovimientoAhorroHandler(
    ICuentaAhorroRepositorio cuentas,
    ITurnoCajaRepositorio turnos,
    IAsientoRepositorio asientos,
    ICuentaContableRepositorio planCuentas,
    IPeriodoRepositorio periodos,
    IMapeoRolProductoRepositorio roles,
    ICargoRepositorio catalogoCargos,
    ICargoCuentaAhorroRepositorio cargosCuenta,
    ICierreContableRepositorio cierres,
    IUnitOfWork unitOfWork,
    IFechaOperativa fecha)
    : IManejadorComando<DeshacerMovimientoAhorro, Guid>
{
    public async Task<Resultado<Guid>> Handle(DeshacerMovimientoAhorro comando, CancellationToken ct)
    {
        var cuenta = await cuentas.ObtenerPorIdAsync(comando.CuentaId, ct);
        if (cuenta is null)
            return DomainError.NotFound("Cuenta de ahorro", comando.CuentaId);

        var usuario = comando.UsuarioId.Trim();
        try
        {
            var original = cuenta.ExigirDeshacible(comando.MovimientoId);

            var turno = await CorreccionDeMovimiento.TurnoDelMovimientoAsync(turnos, original, usuario, ct);
            if (!turno.EsExitoso)
                return Resultado<Guid>.Fallido(turno.Errores);

            var contexto = new ContextoRetiro(
                cuentas, cargosCuenta, catalogoCargos, turnos, asientos, planCuentas, periodos, roles, cierres);
            var reverso = await CorreccionDeMovimiento.DeshacerAsync(
                contexto, cuenta, original, turno.Valor, comando.Motivo, usuario, fecha.Hoy, ct);
            if (!reverso.EsExitoso)
                return Resultado<Guid>.Fallido(reverso.Errores);

            await unitOfWork.GuardarCambiosAsync(ct);
            return reverso.Valor.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}

internal sealed class AjustarMovimientoAhorroHandler(
    ICuentaAhorroRepositorio cuentas,
    IMedioPagoRepositorio medios,
    ITurnoCajaRepositorio turnos,
    IAsientoRepositorio asientos,
    ICuentaContableRepositorio planCuentas,
    IPeriodoRepositorio periodos,
    IMapeoRolProductoRepositorio roles,
    ICargoRepositorio catalogoCargos,
    ICargoCuentaAhorroRepositorio cargosCuenta,
    ICierreContableRepositorio cierres,
    IUnitOfWork unitOfWork,
    IFechaOperativa fecha)
    : IManejadorComando<AjustarMovimientoAhorro, Guid>
{
    public async Task<Resultado<Guid>> Handle(AjustarMovimientoAhorro comando, CancellationToken ct)
    {
        var cuenta = await cuentas.ObtenerPorIdAsync(comando.CuentaId, ct);
        if (cuenta is null)
            return DomainError.NotFound("Cuenta de ahorro", comando.CuentaId);

        var usuario = comando.UsuarioId.Trim();
        try
        {
            var original = cuenta.ExigirDeshacible(comando.MovimientoId);
            if (comando.NuevoMonto == original.Monto)
                return DomainError.BusinessRule("El nuevo monto es igual al registrado; no hay nada que ajustar.");

            var medio = original.MedioPagoId is { } medioId ? await medios.ObtenerPorIdAsync(medioId, ct) : null;
            if (medio is null)
                return DomainError.BusinessRule(
                    "El movimiento no tiene medio de pago registrado; deshágalo y vuelva a registrarlo.");

            var turno = await CorreccionDeMovimiento.TurnoDelMovimientoAsync(turnos, original, usuario, ct);
            if (!turno.EsExitoso)
                return Resultado<Guid>.Fallido(turno.Errores);

            var contexto = new ContextoRetiro(
                cuentas, cargosCuenta, catalogoCargos, turnos, asientos, planCuentas, periodos, roles, cierres);
            var reverso = await CorreccionDeMovimiento.DeshacerAsync(
                contexto, cuenta, original, turno.Valor, comando.Motivo, usuario, fecha.Hoy, ct);
            if (!reverso.EsExitoso)
                return Resultado<Guid>.Fallido(reverso.Errores);

            // El movimiento corregido pasa por las mismas reglas que uno nuevo: piso, comisiones de retiro, caja y asiento.
            Guid nuevo;
            if (original.Tipo == TipoMovimientoAhorro.Deposito)
            {
                var deposito = await DepositoAhorro.AplicarAsync(
                    cuenta, comando.NuevoMonto, medio, turno.Valor, original.Referencia, original.Banco, usuario,
                    turnos, asientos, planCuentas, periodos, roles, cierres, fecha.Hoy, ct);
                if (!deposito.EsExitoso)
                {
                    unitOfWork.DescartarCambios();
                    return Resultado<Guid>.Fallido(deposito.Errores);
                }
                nuevo = cuenta.Movimientos[^1].Id;
            }
            else
            {
                var retiro = await RetiroAhorro.AplicarAsync(contexto, cuenta, comando.NuevoMonto, medio, turno.Valor,
                    original.Referencia, original.Banco, usuario, fecha.Hoy, ct);
                if (!retiro.EsExitoso)
                {
                    unitOfWork.DescartarCambios();
                    return Resultado<Guid>.Fallido(retiro.Errores);
                }
                nuevo = retiro.Valor.Id;
            }

            await unitOfWork.GuardarCambiosAsync(ct);
            return nuevo;
        }
        catch (DomainException ex)
        {
            unitOfWork.DescartarCambios();
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
