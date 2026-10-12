using SICAFIN.Application.Contabilidad;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Ahorros;

/// <summary>
/// Asiento de un renglón del libro de ahorro. Cada tipo de renglón tiene dos lados y cada lado se resuelve por el rol del
/// producto; si el producto no lo tiene, por el lado equivalente de la operación global. La parte de sobregiro del renglón
/// se asienta contra el control de sobregiro, que no tiene respaldo global: sin su cuenta, el renglón se rechaza antes de
/// mover dinero. La cuenta de un impuesto la trae el tramo, y la de ingreso de un cargo, el cargo; ambas prevalecen sobre
/// el rol.
/// </summary>
internal static class ContabilizadorDeAhorro
{
    /// <summary>Repositorios que necesita el asiento de un renglón.</summary>
    public sealed record Contexto(
        IAsientoRepositorio Asientos,
        ICuentaContableRepositorio Plan,
        IPeriodoRepositorio Periodos,
        IMapeoContableRepositorio Mapeos,
        IMapeoRolProductoRepositorio Roles,
        ICierreContableRepositorio? Cierres);

    /// <summary>Lo que el asiento necesita del renglón. Se arma también antes de moverlo, para validar sin dejar rastro.</summary>
    public sealed record Renglon(
        TipoMovimientoAhorro Tipo, decimal Monto, decimal Sobregiro, DateOnly Fecha, Guid OperacionId);

    /// <summary>Operación global que respalda cada tipo de renglón; también es el origen con que se identifica el asiento.</summary>
    public static string OperacionDe(TipoMovimientoAhorro tipo) => tipo switch
    {
        TipoMovimientoAhorro.Deposito => "DEAH",
        TipoMovimientoAhorro.Retiro => "REAH",
        TipoMovimientoAhorro.Interes => "INAH",
        TipoMovimientoAhorro.Cargo => "NDAH",
        TipoMovimientoAhorro.Retencion => "RTAH",
        _ => throw new ArgumentOutOfRangeException(nameof(tipo), tipo, "Tipo de renglón sin operación contable.")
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
    /// ingreso del cargo, si la tiene) o de una retención (la del tramo, obligatoria). Con <paramref name="soloValidar"/>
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

        var partidas = new List<(string Debe, string Haber, decimal Monto)>();

        var normal = renglon.Monto - renglon.Sobregiro;
        if (normal > 0)
        {
            var (rolDebe, rolHaber) = RolesDe(renglon.Tipo);
            var par = await ResolverParAsync(c, cuenta, medioPagoId, rolDebe, rolHaber, renglon.Tipo, cuentaCredito, ct);
            if (!par.EsExitoso)
                return Resultado<int?>.Fallido(par.Errores);
            partidas.Add((par.Valor.Debe, par.Valor.Haber, normal));
        }

        if (renglon.Sobregiro > 0)
        {
            var (rolDebe, rolHaber) = RolesDe(renglon.Tipo);
            var par = await ResolverParAsync(c, cuenta, medioPagoId,
                SustituirControl(rolDebe), rolHaber is null ? null : SustituirControl(rolHaber.Value),
                renglon.Tipo, cuentaCredito, ct);
            if (!par.EsExitoso)
                return Resultado<int?>.Fallido(par.Errores);
            partidas.Add((par.Valor.Debe, par.Valor.Haber, renglon.Sobregiro));
        }

        return await Contabilizador.ContabilizarPartidasAsync(
            c.Asientos, c.Plan, c.Periodos, c.Cierres, cuenta.SucursalId, partidas, detalle, usuarioId.Trim(),
            cuenta.Id, OperacionDe(renglon.Tipo), renglon.Fecha, ct, renglon.OperacionId, soloValidar);
    }

    /// <summary>
    /// Asienta una capitalización: el interés por el canal por defecto y, si hay, su retención contra la cuenta del tramo.
    /// Ambos asientos comparten grupo de transacción, que es la operación de la capitalización.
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

    /// <summary>Roles de los dos lados del renglón normal (sin sobregiro).</summary>
    private static (RolContableAhorro Debe, RolContableAhorro? Haber) RolesDe(TipoMovimientoAhorro tipo) => tipo switch
    {
        TipoMovimientoAhorro.Deposito => (RolContableAhorro.ReferenciaFondos, RolContableAhorro.Control),
        TipoMovimientoAhorro.Retiro => (RolContableAhorro.Control, RolContableAhorro.ReferenciaFondos),
        TipoMovimientoAhorro.Interes => (RolContableAhorro.InteresSobreAhorros, RolContableAhorro.Control),
        TipoMovimientoAhorro.Cargo => (RolContableAhorro.Control, RolContableAhorro.IngresosPorCargos),
        TipoMovimientoAhorro.Retencion => (RolContableAhorro.Control, null),
        _ => throw new ArgumentOutOfRangeException(nameof(tipo), tipo, "Tipo de renglón sin roles contables.")
    };

    /// <summary>En la parte de sobregiro, el control del ahorro se reemplaza por el control de sobregiro del mismo lado.</summary>
    private static RolContableAhorro SustituirControl(RolContableAhorro rol) =>
        rol == RolContableAhorro.Control ? RolContableAhorro.ControlSobregiro : rol;

    private static async Task<Resultado<(string Debe, string Haber)>> ResolverParAsync(
        Contexto c,
        CuentaAhorro cuenta,
        Guid medioPagoId,
        RolContableAhorro rolDebe,
        RolContableAhorro? rolHaber,
        TipoMovimientoAhorro tipo,
        string? cuentaCredito,
        CancellationToken ct)
    {
        var debe = await ResolvedorCuentaContable.ResolverConRespaldoAsync(
            c.Roles, c.Mapeos, cuenta.ProductoAhorroId, rolDebe, medioPagoId, RespaldoDe(rolDebe, tipo), ladoDebe: true, ct);
        if (!debe.EsExitoso)
            return Resultado<(string, string)>.Fallido(debe.Errores);

        var cuentaExplicita = tipo is TipoMovimientoAhorro.Cargo or TipoMovimientoAhorro.Retencion ? cuentaCredito : null;
        if (cuentaExplicita is not null)
            return (debe.Valor, cuentaExplicita);

        if (rolHaber is not { } rol)
            return DomainError.Invalid("El renglón no tiene un lado de crédito contable.");

        var haber = await ResolvedorCuentaContable.ResolverConRespaldoAsync(
            c.Roles, c.Mapeos, cuenta.ProductoAhorroId, rol, medioPagoId, RespaldoDe(rol, tipo), ladoDebe: false, ct);
        if (!haber.EsExitoso)
            return Resultado<(string, string)>.Fallido(haber.Errores);

        return (debe.Valor, haber.Valor);
    }

    /// <summary>El control de sobregiro no tiene respaldo en la operación global; el resto cae a la operación del renglón.</summary>
    private static string? RespaldoDe(RolContableAhorro rol, TipoMovimientoAhorro tipo) =>
        rol == RolContableAhorro.ControlSobregiro ? null : OperacionDe(tipo);
}
