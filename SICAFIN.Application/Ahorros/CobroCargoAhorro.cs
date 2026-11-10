using SICAFIN.Application.Contabilidad;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Ahorros;

/// <summary>Repositorios que necesita un cobro de cargo (para pasarlos juntos entre los manejadores).</summary>
internal sealed record ContextoCobroCargo(
    ICuentaAhorroRepositorio Cuentas,
    ICargoCuentaAhorroRepositorio CargosCuenta,
    ICargoRepositorio Catalogo,
    IAsientoRepositorio Asientos,
    ICuentaContableRepositorio Plan,
    IPeriodoRepositorio Periodos,
    IMapeoRolProductoRepositorio Roles,
    ICierreContableRepositorio? Cierres);

/// <summary>
/// Cobra un cargo de la cuenta: descuenta la libreta, deja constancia en el cargo y asienta el cargo por rol (control del
/// socio contra la cuenta de ingreso). La cuenta de ingreso del cargo, si la tiene, prevalece sobre la del rol; se lee del
/// catálogo al cobrar. Todo o nada: el llamador guarda en su unidad de trabajo.
/// </summary>
internal static class CobroCargoAhorro
{
    /// <summary>
    /// Cobra <paramref name="monto"/> por el cargo. Si el cargo es por evento (retiro) registra el cobro sin pendiente;
    /// si no, abona su pendiente. Lanza <see cref="DomainException"/> si la cuenta no tiene saldo o el cargo no admite
    /// el cobro, antes de modificar nada. Con <paramref name="operacionId"/> el cargo pertenece a la operación que lo
    /// origina (la comisión de un retiro), y deshacer esa operación sabe que arrastra el cargo.
    /// </summary>
    public static async Task<Resultado<int?>> CobrarAsync(
        ContextoCobroCargo c,
        CuentaAhorro cuenta,
        CargoCuentaAhorro cargo,
        decimal monto,
        string usuarioId,
        DateOnly fecha,
        CancellationToken ct,
        Cargo? definicion = null,
        Guid? operacionId = null)
    {
        // La definición del catálogo se puede pasar ya cargada (apertura de cuenta) para no consultarla otra vez.
        definicion ??= await c.Catalogo.ObtenerPorIdAsync(cargo.CargoId, ct);

        // Primero lo que no depende del saldo (cargo vigente, pendiente, vencimiento) para que un cobro imposible falle
        // por su verdadero motivo; después la libreta (que valida el saldo) y por último el cargo: nada queda a medias.
        cargo.ExigirCobrable(monto, fecha);
        var renglon = cuenta.AplicarCargo(monto, fecha, usuarioId, cargo.Nombre, operacionId);
        if (cargo.Momento.EsPorEvento())
            cargo.RegistrarCobroPorEvento(monto, fecha, usuarioId);
        else
            cargo.Pagar(monto, fecha, usuarioId);

        cuenta.EstablecerModificadoPor(usuarioId);
        cargo.EstablecerModificadoPor(usuarioId);
        c.Cuentas.Actualizar(cuenta);
        c.CargosCuenta.Actualizar(cargo);

        return await ContabilizadorDeAhorro.AsentarAsync(
            Asiento(c), cuenta, ContabilizadorDeAhorro.DeMovimiento(renglon), MapeoRolProducto.CanalPorDefecto,
            usuarioId, $"Cargo {cargo.Nombre} {cuenta.NumeroCuenta}",
            cuentaCredito: definicion?.CuentaIngresoCodigo, ct: ct);
    }

    /// <summary>
    /// Comprueba, sin mover nada, que el cobro se podría asentar: candado de cierre contable de la agencia, roles de ahorro del producto,
    /// período y cuentas (la de ingreso del cargo, si la tiene). Un lote la usa para omitir un cargo cuyo asiento se
    /// rechazaría en vez de abortar el cierre completo.
    /// </summary>
    public static async Task<Resultado<int?>> ValidarAsientoAsync(
        ContextoCobroCargo c,
        CuentaAhorro cuenta,
        CargoCuentaAhorro cargo,
        decimal monto,
        string usuarioId,
        DateOnly fecha,
        CancellationToken ct)
    {
        var definicion = await c.Catalogo.ObtenerPorIdAsync(cargo.CargoId, ct);
        var previsto = ContabilizadorDeAhorro.Previsto(TipoMovimientoAhorro.Cargo, cuenta.Saldo, monto, fecha);

        return await ContabilizadorDeAhorro.AsentarAsync(
            Asiento(c), cuenta, previsto, MapeoRolProducto.CanalPorDefecto,
            usuarioId, $"Cargo {cargo.Nombre} {cuenta.NumeroCuenta}",
            cuentaCredito: definicion?.CuentaIngresoCodigo, soloValidar: true, ct: ct);
    }

    private static ContabilizadorDeAhorro.Contexto Asiento(ContextoCobroCargo c) =>
        new(c.Asientos, c.Plan, c.Periodos, c.Roles, c.Cierres);
}
