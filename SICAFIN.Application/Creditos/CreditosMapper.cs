using SICAFIN.Domain.Creditos;

namespace SICAFIN.Application.Creditos;

internal static class CreditosMapper
{
    public static Dtos.CuotaDto ADto(CuotaCredito c) => new(
        c.Numero, c.Vencimiento, c.Capital, c.Interes, c.Total, c.Estado.ToString())
        { CapitalPagado = c.CapitalPagado, InteresPagado = c.InteresPagado };

    public static Dtos.GaranteDto ADto(GaranteCredito g) => new(
        g.ClienteId, g.Nombres, g.Cedula, g.MontoGarantia)
        { Id = g.Id, Estado = g.Estado.ToString(), Tipo = g.Tipo.ToString(), MontoEjecutado = g.MontoEjecutado };

    public static Dtos.GarantiaDto ADto(GarantiaCredito g) => new(
        g.Descripcion, g.ValorDeclarado);

    public static Dtos.TransaccionDto ADto(TransaccionCredito t) => new(
        t.Tipo.ToString(), t.Monto, t.ACapital, t.AInteres, t.AMora, t.Fecha, t.UsuarioId, t.Referencia)
        { ACargo = t.ACargo, Secuencia = t.Secuencia };

    public static Dtos.CreditoDto ADto(Credito c) => new(
        c.Id, c.NumeroCredito, c.ClienteId, c.ProductoCreditoId,
        c.MontoSolicitado, c.MontoAprobado, c.TasaAnual, c.PlazoMeses,
        c.Estado.ToString(), c.FechaSolicitud, c.FechaAprobacion, c.FechaDesembolso,
        c.SaldoCapital,
        c.Cuotas.OrderBy(q => q.Numero).Select(ADto).ToList().AsReadOnly(),
        c.Garantes.Select((g, indice) => ADto(g) with { IndiceOriginal = indice }).ToList().AsReadOnly(),
        c.Garantias.Select(ADto).ToList().AsReadOnly(),
        c.Transacciones.Select(ADto).ToList().AsReadOnly())
        {
            SaldoAFavor = c.SaldoAFavor,
            SucursalId = c.SucursalId,
            UltimoPagoReversible = c.Estado is EstadoCredito.Activo or EstadoCredito.Pagado
                && c.Transacciones.Count > 0 && c.UltimoMovimientoReversible() is { } pago ? ADto(pago) : null,
        };

    public static Dtos.CreditoDto ADto(Credito c, DateOnly fecha) => ADto(c) with
    {
        TotalAdeudado = c.TotalAdeudado(fecha),
        Cuotas = c.Cuotas.OrderBy(q => q.Numero).Select(q => ADto(q) with
        {
            MoraPendiente = c.MoraCuota(q, fecha),
            CargosPendientes = c.Cargos.Where(cargo => cargo.CuotaNumero == q.Numero).Sum(cargo => cargo.Saldo)
        }).ToList().AsReadOnly()
    };
}
