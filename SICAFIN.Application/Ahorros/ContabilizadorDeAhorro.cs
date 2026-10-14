using SICAFIN.Application.Contabilidad;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Ahorros;

/// <summary>
/// Asiento de un renglón del libro de ahorro y del devengo diario. Cada lado sale del rol de ahorro del producto (y el canal
/// de pago, para los fondos): no hay cuentas de respaldo. La parte de sobregiro del renglón se asienta contra el control de
/// sobregiro. La cuenta de un impuesto la trae el tramo, y la de ingreso de un cargo, el cargo; ambas prevalecen sobre el
/// rol. El interés se asienta en dos pasos: el devengo acredita el pasivo de intereses causados y el abono lo debita.
/// </summary>
internal static class ContabilizadorDeAhorro
{
    /// <summary>Origen del asiento del devengo diario.</summary>
    public const string OrigenDevengo = "AHORRO_DEVENGO";

    /// <summary>Repositorios que necesita el asiento de un renglón.</summary>
    public sealed record Contexto(
        IAsientoRepositorio Asientos,
        ICuentaContableRepositorio Plan,
        IPeriodoRepositorio Periodos,
        IMapeoRolProductoRepositorio Roles,
        ICierreContableRepositorio? Cierres);

    /// <summary>Lo que el asiento necesita del renglón. Se arma también antes de moverlo, para validar sin dejar rastro.</summary>
    public sealed record Renglon(
        TipoMovimientoAhorro Tipo, decimal Monto, decimal Sobregiro, DateOnly Fecha, Guid OperacionId);

    /// <summary>Origen con que el asiento se identifica en el libro contable, según el tipo de renglón.</summary>
    public static string OrigenDe(TipoMovimientoAhorro tipo) => tipo switch
    {
        TipoMovimientoAhorro.Deposito => "AHORRO_DEPOSITO",
        TipoMovimientoAhorro.Retiro => "AHORRO_RETIRO",
        TipoMovimientoAhorro.Interes => "AHORRO_INTERES",
        TipoMovimientoAhorro.Cargo => "AHORRO_CARGO",
        TipoMovimientoAhorro.Retencion => "AHORRO_RETENCION",
        TipoMovimientoAhorro.ReversoDeposito => "AHORRO_REVERSO_DEPOSITO",
        TipoMovimientoAhorro.ReversoRetiro => "AHORRO_REVERSO_RETIRO",
        TipoMovimientoAhorro.TransferenciaSalida => "AHORRO_TRANSFERENCIA_SALIDA",
        TipoMovimientoAhorro.TransferenciaEntrada => "AHORRO_TRANSFERENCIA_ENTRADA",
        TipoMovimientoAhorro.Abandono => "AHORRO_ABANDONO",
        TipoMovimientoAhorro.Dividendo => "AHORRO_DIVIDENDO",
        _ => throw new ArgumentOutOfRangeException(nameof(tipo), tipo, "Tipo de renglón sin origen contable.")
    };

    /// <summary>Renglón de un movimiento ya asentado en el libro.</summary>
    public static Renglon DeMovimiento(MovimientoAhorro movimiento) =>
        new(movimiento.Tipo, movimiento.Monto, movimiento.MontoSobregiro, movimiento.FechaValor,
            movimiento.OperacionId ?? Guid.Empty);

    /// <summary>Renglón previsto: el que se asentaría si el saldo fuera <paramref name="saldoAnterior"/>, sin moverlo.</summary>
    public static Renglon Previsto(TipoMovimientoAhorro tipo, decimal saldoAnterior, decimal monto, DateOnly fecha) =>
        new(tipo, monto, CuentaAhorro.SobregiroDe(tipo, saldoAnterior, monto), fecha, Guid.Empty);

    /// <summary>
    /// Asienta el renglón. <paramref name="cuentaCredito"/> es la cuenta explícita del lado de crédito de un cargo (la de
    /// ingreso del cargo, si la tiene) o de una retención (la del tramo, obligatoria). En una transferencia es la cuenta del
    /// pasivo de transferencias: va al haber de la salida y al debe de la entrada; en un dividendo, la de dividendos por
    /// pagar, al debe. Con <paramref name="soloValidar"/>
    /// comprueba que el asiento se podría hacer sin crearlo.
    /// </summary>
    public static async Task<Resultado<int?>> AsentarAsync(
        Contexto c,
        CuentaAhorro cuenta,
        Renglon renglon,
        Guid medioPagoId,
        string usuarioId,
        string detalle,
        string? cuentaCredito = null,
        bool soloValidar = false,
        CancellationToken ct = default)
    {
        if (renglon.Tipo == TipoMovimientoAhorro.Retencion && string.IsNullOrWhiteSpace(cuentaCredito))
            return DomainError.Invalid("La retención necesita la cuenta de impuesto de su tramo.");

        var esTransferencia = renglon.Tipo is TipoMovimientoAhorro.TransferenciaSalida
            or TipoMovimientoAhorro.TransferenciaEntrada;
        if (esTransferencia && string.IsNullOrWhiteSpace(cuentaCredito))
            return DomainError.Invalid("La transferencia necesita la cuenta del pasivo de transferencias.");
        if (renglon.Tipo == TipoMovimientoAhorro.Dividendo && string.IsNullOrWhiteSpace(cuentaCredito))
            return DomainError.Invalid("El dividendo necesita la cuenta de dividendos por pagar.");

        var (rolDebe, rolHaber) = RolesDe(renglon.Tipo);
        var cuentaExplicita = renglon.Tipo is TipoMovimientoAhorro.Cargo or TipoMovimientoAhorro.Retencion
            or TipoMovimientoAhorro.TransferenciaSalida ? cuentaCredito : null;
        var cuentaDebeExplicita = renglon.Tipo is TipoMovimientoAhorro.TransferenciaEntrada
            or TipoMovimientoAhorro.Dividendo ? cuentaCredito : null;
        var partidas = new List<(string Debe, string Haber, decimal Monto)>();

        var normal = renglon.Monto - renglon.Sobregiro;
        if (normal > 0)
        {
            var par = await ResolverParAsync(
                c, cuenta, medioPagoId, rolDebe, rolHaber, cuentaExplicita, cuentaDebeExplicita, ct);
            if (!par.EsExitoso)
                return Resultado<int?>.Fallido(par.Errores);
            partidas.Add((par.Valor.Debe, par.Valor.Haber, normal));
        }

        if (renglon.Sobregiro > 0)
        {
            var par = await ResolverParAsync(c, cuenta, medioPagoId,
                rolDebe is null ? null : SustituirControl(rolDebe.Value),
                rolHaber is null ? null : SustituirControl(rolHaber.Value),
                cuentaExplicita, cuentaDebeExplicita, ct);
            if (!par.EsExitoso)
                return Resultado<int?>.Fallido(par.Errores);
            partidas.Add((par.Valor.Debe, par.Valor.Haber, renglon.Sobregiro));
        }

        return await Contabilizador.ContabilizarPartidasAsync(
            c.Asientos, c.Plan, c.Periodos, c.Cierres, cuenta.SucursalId, partidas, detalle, usuarioId.Trim(),
            cuenta.Id, OrigenDe(renglon.Tipo), renglon.Fecha, ct, renglon.OperacionId, soloValidar);
    }

    /// <summary>
    /// Asienta una capitalización: el interés abonado (contra intereses causados por pagar) y, si hay, su retención contra la
    /// cuenta del tramo. Ambos asientos comparten grupo de transacción, que es la operación de la capitalización.
    /// </summary>
    public static async Task<Resultado<int?>> AsentarCapitalizacionAsync(
        Contexto c,
        CuentaAhorro cuenta,
        CapitalizadorInteres.Capitalizacion capitalizacion,
        TramoImpuesto? tramo,
        string usuarioId,
        string detalleInteres,
        string detalleRetencion,
        CancellationToken ct)
    {
        var interes = await AsentarAsync(c, cuenta, DeMovimiento(capitalizacion.Interes), MapeoRolProducto.CanalPorDefecto,
            usuarioId, detalleInteres, ct: ct);
        if (!interes.EsExitoso || capitalizacion.Retencion is null)
            return interes;

        return await AsentarAsync(c, cuenta, DeMovimiento(capitalizacion.Retencion), MapeoRolProducto.CanalPorDefecto,
            usuarioId, detalleRetencion, cuentaCredito: tramo?.CuentaHaberCodigo, ct: ct);
    }

    /// <summary>
    /// Asienta el devengo de un día (o de varios, si el lote se atrasó): gasto por intereses contra intereses causados por
    /// pagar. Es ajeno al saldo de la cuenta: el dinero no se mueve hasta el abono.
    /// </summary>
    public static async Task<Resultado<int?>> AsentarDevengoAsync(
        Contexto c,
        CuentaAhorro cuenta,
        decimal monto,
        DateOnly fecha,
        string usuarioId,
        string detalle,
        CancellationToken ct)
    {
        if (monto <= 0)
            return (int?)null;

        var par = await ResolverParAsync(c, cuenta, MapeoRolProducto.CanalPorDefecto,
            RolContableAhorro.InteresSobreAhorros, RolContableAhorro.InteresCausadoPorPagar, null, null, ct);
        if (!par.EsExitoso)
            return Resultado<int?>.Fallido(par.Errores);

        return await Contabilizador.ContabilizarPartidasAsync(
            c.Asientos, c.Plan, c.Periodos, c.Cierres, cuenta.SucursalId,
            [(par.Valor.Debe, par.Valor.Haber, monto)], detalle, usuarioId.Trim(),
            cuenta.Id, OrigenDevengo, fecha, ct);
    }

    /// <summary>
    /// Roles de los dos lados del renglón normal (sin sobregiro). Un lado nulo es una cuenta explícita: el crédito de un
    /// cargo, una retención o la salida de una transferencia, y el débito de la entrada de una transferencia.
    /// </summary>
    private static (RolContableAhorro? Debe, RolContableAhorro? Haber) RolesDe(TipoMovimientoAhorro tipo) => tipo switch
    {
        TipoMovimientoAhorro.Deposito => (RolContableAhorro.ReferenciaFondos, RolContableAhorro.Control),
        TipoMovimientoAhorro.Retiro => (RolContableAhorro.Control, RolContableAhorro.ReferenciaFondos),
        TipoMovimientoAhorro.Interes => (RolContableAhorro.InteresCausadoPorPagar, RolContableAhorro.Control),
        TipoMovimientoAhorro.Cargo => (RolContableAhorro.Control, RolContableAhorro.IngresosPorCargos),
        TipoMovimientoAhorro.Retencion => (RolContableAhorro.Control, null),
        // Los reversos son el espejo del movimiento que deshacen: deshacer un depósito saca los fondos y deshacer un
        // retiro los devuelve.
        TipoMovimientoAhorro.ReversoDeposito => (RolContableAhorro.Control, RolContableAhorro.ReferenciaFondos),
        TipoMovimientoAhorro.ReversoRetiro => (RolContableAhorro.ReferenciaFondos, RolContableAhorro.Control),
        // La transferencia no toca fondos: sale del control de la cuenta de origen hacia el pasivo de transferencias, y de
        // ese pasivo entra al control de la cuenta de destino.
        TipoMovimientoAhorro.TransferenciaSalida => (RolContableAhorro.Control, null),
        TipoMovimientoAhorro.TransferenciaEntrada => (null, RolContableAhorro.Control),
        // El saldo de una cuenta abandonada pasa al pasivo por cuentas inactivas; el dividendo sale del pasivo de excedentes
        // por pagar (cuenta explícita) y entra al control de la cuenta.
        TipoMovimientoAhorro.Abandono => (RolContableAhorro.Control, RolContableAhorro.PasivoPorEscheat),
        TipoMovimientoAhorro.Dividendo => (null, RolContableAhorro.Control),
        _ => throw new ArgumentOutOfRangeException(nameof(tipo), tipo, "Tipo de renglón sin roles contables.")
    };

    /// <summary>En la parte de sobregiro, el control del ahorro se reemplaza por el control de sobregiro del mismo lado.</summary>
    private static RolContableAhorro SustituirControl(RolContableAhorro rol) =>
        rol == RolContableAhorro.Control ? RolContableAhorro.ControlSobregiro : rol;

    private static async Task<Resultado<(string Debe, string Haber)>> ResolverParAsync(
        Contexto c,
        CuentaAhorro cuenta,
        Guid medioPagoId,
        RolContableAhorro? rolDebe,
        RolContableAhorro? rolHaber,
        string? cuentaExplicita,
        string? cuentaDebeExplicita,
        CancellationToken ct)
    {
        string debeCuenta;
        if (cuentaDebeExplicita is not null)
        {
            debeCuenta = cuentaDebeExplicita;
        }
        else
        {
            if (rolDebe is not { } rolD)
                return DomainError.Invalid("El renglón no tiene un lado de débito contable.");

            var debe = await ResolvedorCuentaContable.ResolverRolAhorroAsync(
                c.Roles, cuenta.ProductoAhorroId, rolD, medioPagoId, ct);
            if (!debe.EsExitoso)
                return Resultado<(string, string)>.Fallido(debe.Errores);
            debeCuenta = debe.Valor;
        }

        if (cuentaExplicita is not null)
            return (debeCuenta, cuentaExplicita);

        if (rolHaber is not { } rol)
            return DomainError.Invalid("El renglón no tiene un lado de crédito contable.");

        var haber = await ResolvedorCuentaContable.ResolverRolAhorroAsync(
            c.Roles, cuenta.ProductoAhorroId, rol, medioPagoId, ct);
        if (!haber.EsExitoso)
            return Resultado<(string, string)>.Fallido(haber.Errores);

        return (debeCuenta, haber.Valor);
    }
}
