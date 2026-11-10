using SICAFIN.Application.Contabilidad;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Aportes;

/// <summary>
/// Asientos de los certificados de aportación y de los excedentes. La compra y la devolución salen de los roles del
/// producto de aporte (fondos y capital); la declaración y el pago de excedentes usan actividades financieras de la
/// organización para el patrimonio y el pasivo, porque el reparto abarca todas las cuentas. No hay cuentas de respaldo:
/// si falta una, la operación se rechaza nombrando el rol o la actividad.
/// </summary>
internal static class ContabilizadorDeAportes
{
    public const string OrigenCompra = "APORTE_COMPRA";
    public const string OrigenDevolucion = "APORTE_DEVOLUCION";
    public const string OrigenExcedenteDeclarado = "EXCEDENTE_DECLARACION";
    public const string OrigenExcedentePagado = "EXCEDENTE_PAGO";

    /// <summary>Repositorios que necesita el asiento.</summary>
    public sealed record Contexto(
        IAsientoRepositorio Asientos,
        ICuentaContableRepositorio Plan,
        IPeriodoRepositorio Periodos,
        IMapeoRolAporteRepositorio Roles,
        IMapeoActividadFinancieraRepositorio Actividades,
        ICierreContableRepositorio? Cierres);

    /// <summary>Compra de certificados: los fondos del canal se debitan y el capital social se acredita.</summary>
    public static Task<Resultado<int?>> AsentarCompraAsync(
        Contexto c, Guid? sucursalId, Guid productoAporteId, Guid medioPagoId, decimal monto,
        string detalle, string usuarioId, Guid origenId, DateOnly fecha, CancellationToken ct) =>
        AsentarEntreRolesAsync(c, sucursalId, productoAporteId, medioPagoId,
            RolContableAporte.ReferenciaFondos, RolContableAporte.CapitalSocial, monto,
            detalle, usuarioId, origenId, OrigenCompra, fecha, ct);

    /// <summary>Devolución de aportes: el capital social se debita y los fondos del canal se acreditan.</summary>
    public static Task<Resultado<int?>> AsentarDevolucionAsync(
        Contexto c, Guid? sucursalId, Guid productoAporteId, Guid medioPagoId, decimal monto,
        string detalle, string usuarioId, Guid origenId, DateOnly fecha, CancellationToken ct) =>
        AsentarEntreRolesAsync(c, sucursalId, productoAporteId, medioPagoId,
            RolContableAporte.CapitalSocial, RolContableAporte.ReferenciaFondos, monto,
            detalle, usuarioId, origenId, OrigenDevolucion, fecha, ct);

    /// <summary>
    /// Declaración del excedente: el patrimonio de excedentes por distribuir se debita y el pasivo de excedentes por pagar
    /// se acredita. Las dos cuentas son de la organización.
    /// </summary>
    public static async Task<Resultado<int?>> AsentarDeclaracionAsync(
        IAsientoRepositorio asientos,
        ICuentaContableRepositorio plan,
        IPeriodoRepositorio periodos,
        IMapeoActividadFinancieraRepositorio actividades,
        ICierreContableRepositorio? cierres,
        Guid? sucursalId, decimal monto, string detalle, string usuarioId, Guid origenId,
        DateOnly fecha, CancellationToken ct)
    {
        var debe = await ResolvedorCuentaContable.ResolverActividadAsync(
            actividades, ActividadFinanciera.ExcedentesPorDistribuir, ct);
        if (!debe.EsExitoso)
            return Resultado<int?>.Fallido(debe.Errores);

        var haber = await ResolvedorCuentaContable.ResolverActividadAsync(
            actividades, ActividadFinanciera.DividendosPorPagar, ct);
        if (!haber.EsExitoso)
            return Resultado<int?>.Fallido(haber.Errores);

        return await Contabilizador.ContabilizarPartidasAsync(
            asientos, plan, periodos, cierres, sucursalId, [(debe.Valor, haber.Valor, monto)],
            detalle, usuarioId, origenId, OrigenExcedenteDeclarado, fecha, ct);
    }

    /// <summary>Pago del excedente: el pasivo de excedentes por pagar se debita y los fondos del canal se acreditan.</summary>
    public static async Task<Resultado<int?>> AsentarPagoExcedenteAsync(
        Contexto c, Guid? sucursalId, Guid productoAporteId, Guid medioPagoId, decimal monto,
        string detalle, string usuarioId, Guid origenId, DateOnly fecha, CancellationToken ct)
    {
        var debe = await ResolvedorCuentaContable.ResolverActividadAsync(
            c.Actividades, ActividadFinanciera.DividendosPorPagar, ct);
        if (!debe.EsExitoso)
            return Resultado<int?>.Fallido(debe.Errores);

        var haber = await ResolvedorCuentaContable.ResolverRolAporteAsync(
            c.Roles, productoAporteId, RolContableAporte.ReferenciaFondos, medioPagoId, ct);
        if (!haber.EsExitoso)
            return Resultado<int?>.Fallido(haber.Errores);

        return await Contabilizador.ContabilizarPartidasAsync(
            c.Asientos, c.Plan, c.Periodos, c.Cierres, sucursalId, [(debe.Valor, haber.Valor, monto)],
            detalle, usuarioId, origenId, OrigenExcedentePagado, fecha, ct);
    }

    private static async Task<Resultado<int?>> AsentarEntreRolesAsync(
        Contexto c, Guid? sucursalId, Guid productoAporteId, Guid medioPagoId,
        RolContableAporte rolDebe, RolContableAporte rolHaber, decimal monto,
        string detalle, string usuarioId, Guid origenId, string origen, DateOnly fecha, CancellationToken ct)
    {
        if (monto <= 0)
            return (int?)null;

        var debe = await ResolvedorCuentaContable.ResolverRolAporteAsync(
            c.Roles, productoAporteId, rolDebe, medioPagoId, ct);
        if (!debe.EsExitoso)
            return Resultado<int?>.Fallido(debe.Errores);

        var haber = await ResolvedorCuentaContable.ResolverRolAporteAsync(
            c.Roles, productoAporteId, rolHaber, medioPagoId, ct);
        if (!haber.EsExitoso)
            return Resultado<int?>.Fallido(haber.Errores);

        return await Contabilizador.ContabilizarPartidasAsync(
            c.Asientos, c.Plan, c.Periodos, c.Cierres, sucursalId, [(debe.Valor, haber.Valor, monto)],
            detalle, usuarioId, origenId, origen, fecha, ct);
    }
}
