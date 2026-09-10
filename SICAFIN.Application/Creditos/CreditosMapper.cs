using SICAFIN.Domain.Creditos;

namespace SICAFIN.Application.Creditos;

internal static class CreditosMapper
{
    public static Dtos.CuotaDto ADto(CuotaCredito c) => new(
        c.Numero, c.Vencimiento, c.Capital, c.Interes, c.Total, c.Estado.ToString());

    public static Dtos.GaranteDto ADto(GaranteCredito g) => new(
        g.ClienteId, g.Nombres, g.Cedula, g.MontoGarantia);

    public static Dtos.GarantiaDto ADto(GarantiaCredito g) => new(
        g.Descripcion, g.ValorDeclarado);

    public static Dtos.TransaccionDto ADto(TransaccionCredito t) => new(
        t.Tipo.ToString(), t.Monto, t.ACapital, t.AInteres, t.AMora, t.Fecha, t.UsuarioId, t.Referencia);

    public static Dtos.CreditoDto ADto(Credito c) => new(
        c.Id, c.NumeroCredito, c.ClienteId, c.ProductoCreditoId,
        c.MontoSolicitado, c.MontoAprobado, c.TasaAnual, c.PlazoMeses,
        c.Estado.ToString(), c.FechaSolicitud, c.FechaAprobacion, c.FechaDesembolso,
        c.SaldoCapital,
        c.Cuotas.Select(ADto).ToList().AsReadOnly(),
        c.Garantes.Select(ADto).ToList().AsReadOnly(),
        c.Garantias.Select(ADto).ToList().AsReadOnly(),
        c.Transacciones.Select(ADto).ToList().AsReadOnly());
}
