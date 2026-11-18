using SICAFIN.Application.Contabilidad;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Ahorros.Handlers;

/// <summary>Repositorios que necesita aplicar un retiro (para pasarlos juntos entre los manejadores).</summary>
internal sealed record ContextoRetiro(
    ICuentaAhorroRepositorio Cuentas,
    ICargoCuentaAhorroRepositorio CargosCuenta,
    ICargoRepositorio Catalogo,
    ITurnoCajaRepositorio Turnos,
    IAsientoRepositorio Asientos,
    ICuentaContableRepositorio Plan,
    IPeriodoRepositorio Periodos,
    IMapeoRolProductoRepositorio Roles,
    ICierreContableRepositorio Cierres);

/// <summary>
/// Aplica un retiro a la libreta (movimiento, caja, asiento y comisiones de retiro) sin confirmar la unidad de trabajo. Lo
/// comparten el retiro de ventanilla y el ajuste de un movimiento, para que el ajuste sea UNA sola transacción. La comisión
/// de retiro se calcula antes de mover nada, porque el saldo disponible debe cubrir el retiro y su comisión, y comparte la
/// operación del retiro: deshacer el retiro sabe que arrastra sus comisiones.
/// </summary>
internal static class RetiroAhorro
{
    public static async Task<Resultado<MovimientoAhorro>> AplicarAsync(
        ContextoRetiro c,
        CuentaAhorro cuenta,
        decimal monto,
        MedioPago medio,
        TurnoCaja? turno,
        string? referencia,
        string? banco,
        string usuarioId,
        DateOnly fecha,
        CancellationToken ct)
    {
        var comisiones = await ComisionesDeRetiro.CalcularAsync(c.CargosCuenta, cuenta, monto, "el retiro", ct);
        if (!comisiones.EsExitoso)
            return Resultado<MovimientoAhorro>.Fallido(comisiones.Errores);

        var renglon = cuenta.Retirar(monto, fecha, usuarioId, turno?.Id, medio.Id, referencia, banco);
        cuenta.EstablecerModificadoPor(usuarioId);
        c.Cuentas.Actualizar(cuenta);

        if (turno is not null)
        {
            turno.RegistrarMovimiento(TipoMovimientoCaja.Salida, monto,
                usuarioId, $"Retiro {cuenta.NumeroCuenta}", fechaValor: fecha, operacionId: renglon.OperacionId);
            c.Turnos.Actualizar(turno);
        }

        // Con el candado de cierre contable, como la comisión que se asienta en la misma operación: el día cerrado
        // rechaza el retiro completo y no solo cuando la cuenta tiene comisión.
        var contabilizado = await ContabilizadorDeAhorro.AsentarAsync(
            new(c.Asientos, c.Plan, c.Periodos, c.Roles, c.Cierres), cuenta,
            ContabilizadorDeAhorro.DeMovimiento(renglon), medio.Id, usuarioId,
            $"Retiro {cuenta.NumeroCuenta}", ct: ct);
        if (!contabilizado.EsExitoso)
            return Resultado<MovimientoAhorro>.Fallido(contabilizado.Errores);

        var contexto = new ContextoCobroCargo(
            c.Cuentas, c.CargosCuenta, c.Catalogo, c.Asientos, c.Plan, c.Periodos, c.Roles, c.Cierres);
        var cobradas = await ComisionesDeRetiro.CobrarAsync(
            contexto, cuenta, comisiones.Valor, usuarioId, fecha, renglon.OperacionId!.Value, ct);
        if (!cobradas.EsExitoso)
            return Resultado<MovimientoAhorro>.Fallido(cobradas.Errores);

        return renglon;
    }
}

/// <summary>
/// Comisiones de retiro de la cuenta (cargos por evento de retiro). Se calculan antes de mover nada, porque el saldo
/// disponible debe cubrir el monto y sus comisiones, y comparten la operación del movimiento que las origina. Las usan el
/// retiro y la transferencia (cuando el producto cobra la comisión en transferencias).
/// </summary>
internal static class ComisionesDeRetiro
{
    public static async Task<Resultado<IReadOnlyList<(CargoCuentaAhorro Cargo, decimal Monto)>>> CalcularAsync(
        ICargoCuentaAhorroRepositorio cargosCuenta,
        CuentaAhorro cuenta,
        decimal monto,
        string operacion,
        CancellationToken ct)
    {
        var comisiones = new List<(CargoCuentaAhorro Cargo, decimal Monto)>();
        foreach (var cargo in await cargosCuenta.ListarActivosAsync(cuenta.Id, MomentoCargo.Retiro, ct))
        {
            var comision = cargo.CalcularComisionPorEvento(monto);
            if (comision > 0)
                comisiones.Add((cargo, comision));
        }

        var total = comisiones.Sum(x => x.Monto);
        if (total > 0 && cuenta.SaldoDisponible < monto + total)
            return DomainError.BusinessRule(FormattableString.Invariant(
                $"El saldo disponible (${Math.Max(cuenta.SaldoDisponible, 0m):N2}) no cubre {operacion} de ${monto:N2} más las comisiones de retiro (${total:N2})."));

        return comisiones;
    }

    public static async Task<Resultado<int>> CobrarAsync(
        ContextoCobroCargo contexto,
        CuentaAhorro cuenta,
        IReadOnlyList<(CargoCuentaAhorro Cargo, decimal Monto)> comisiones,
        string usuarioId,
        DateOnly fecha,
        Guid operacionId,
        CancellationToken ct)
    {
        foreach (var (cargo, comision) in comisiones)
        {
            var cobro = await CobroCargoAhorro.CobrarAsync(
                contexto, cuenta, cargo, comision, usuarioId, fecha, ct, operacionId: operacionId);
            if (!cobro.EsExitoso)
                return Resultado<int>.Fallido(cobro.Errores);
        }

        return comisiones.Count;
    }
}
