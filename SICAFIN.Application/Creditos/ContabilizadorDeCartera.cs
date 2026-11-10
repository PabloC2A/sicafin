using SICAFIN.Application.Contabilidad;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Creditos;

/// <summary>
/// Asientos de la cartera de créditos. Cada lado sale del rol de crédito del producto (y el canal de pago, para los
/// fondos): no hay cuentas de respaldo, de modo que un producto sin el rol rechaza la operación nombrando el rol que falta.
/// El reverso intercambia débito y crédito de cada renglón.
/// </summary>
internal static class ContabilizadorDeCartera
{
    public const string OrigenDesembolso = "CREDITO_DESEMBOLSO";
    public const string OrigenPago = "CREDITO_PAGO";
    public const string OrigenSobrepago = "CREDITO_SOBREPAGO";
    public const string OrigenReversoPago = "CREDITO_REVERSO_PAGO";
    public const string OrigenDevolucionFavor = "CREDITO_DEVOLUCION_FAVOR";
    public const string OrigenEjecucionGarante = "CREDITO_GARANTE";
    public const string OrigenProvision = "CARTERA_PROVISION";

    /// <summary>Un movimiento de <paramref name="Monto"/> entre dos roles del producto. El que sea cero no se asienta.</summary>
    public sealed record Renglon(RolContableCredito Debe, RolContableCredito Haber, decimal Monto);

    /// <summary>Repositorios que necesita el asiento.</summary>
    public sealed record Contexto(
        IAsientoRepositorio Asientos,
        ICuentaContableRepositorio Plan,
        IPeriodoRepositorio Periodos,
        IMapeoRolCreditoRepositorio Roles,
        ICierreContableRepositorio? Cierres);

    /// <summary>
    /// Cobro de una cuota o ejecución de garante: lo que entra por el canal de pago se reparte entre capital (cartera),
    /// interés, mora y cargos. Los que no tienen monto no generan renglón.
    /// </summary>
    public static IReadOnlyList<Renglon> Cobro(decimal aCapital, decimal aInteres, decimal aMora, decimal aCargo) =>
    [
        new(RolContableCredito.ReferenciaFondos, RolContableCredito.CarteraDeCreditos, aCapital),
        new(RolContableCredito.ReferenciaFondos, RolContableCredito.InteresSobreCreditos, aInteres),
        new(RolContableCredito.ReferenciaFondos, RolContableCredito.InteresDeMora, aMora),
        new(RolContableCredito.ReferenciaFondos, RolContableCredito.IngresosPorComisiones, aCargo)
    ];

    /// <summary>Lo que el socio pagó de más: entra por el canal de pago y queda como valor a su favor.</summary>
    public static IReadOnlyList<Renglon> Sobrepago(decimal monto) =>
        [new(RolContableCredito.ReferenciaFondos, RolContableCredito.SobrepagoAFavorDelSocio, monto)];

    /// <summary>Desembolso: la cartera se debita y los fondos del canal de pago se acreditan.</summary>
    public static IReadOnlyList<Renglon> Desembolso(decimal monto) =>
        [new(RolContableCredito.CarteraDeCreditos, RolContableCredito.ReferenciaFondos, monto)];

    /// <summary>Provisión: gasto contra la provisión acumulada (la acumulada es regularizadora del activo).</summary>
    public static IReadOnlyList<Renglon> Provision(decimal monto) =>
        [new(RolContableCredito.GastoPorProvision, RolContableCredito.ProvisionAcumulada, monto)];

    /// <summary>
    /// Asienta los renglones del crédito de un producto. <paramref name="medioPagoId"/> elige la cuenta de fondos del canal;
    /// sin canal, o si el producto no tiene cuenta para él, se usa la del producto por defecto. Con
    /// <paramref name="invertir"/> genera el reverso. Devuelve el número del asiento, o null si ningún renglón tiene monto.
    /// </summary>
    public static async Task<Resultado<int?>> AsentarAsync(
        Contexto c,
        Guid? sucursalId,
        Guid productoCreditoId,
        Guid? medioPagoId,
        IReadOnlyList<Renglon> renglones,
        string detalle,
        string usuarioId,
        Guid origenId,
        string origen,
        DateOnly fecha,
        CancellationToken ct,
        bool invertir = false,
        Guid? grupoTransaccionId = null)
    {
        var canal = medioPagoId ?? MapeoRolCredito.CanalPorDefecto;
        var partidas = new List<(string Debe, string Haber, decimal Monto)>();
        foreach (var renglon in renglones.Where(r => r.Monto > 0))
        {
            var debe = await ResolvedorCuentaContable.ResolverRolCreditoAsync(
                c.Roles, productoCreditoId, renglon.Debe, canal, ct);
            if (!debe.EsExitoso)
                return Resultado<int?>.Fallido(debe.Errores);

            var haber = await ResolvedorCuentaContable.ResolverRolCreditoAsync(
                c.Roles, productoCreditoId, renglon.Haber, canal, ct);
            if (!haber.EsExitoso)
                return Resultado<int?>.Fallido(haber.Errores);

            partidas.Add(invertir ? (haber.Valor, debe.Valor, renglon.Monto) : (debe.Valor, haber.Valor, renglon.Monto));
        }

        return await Contabilizador.ContabilizarPartidasAsync(
            c.Asientos, c.Plan, c.Periodos, c.Cierres, sucursalId, partidas,
            detalle, usuarioId, origenId, origen, fecha, ct, grupoTransaccionId);
    }
}
