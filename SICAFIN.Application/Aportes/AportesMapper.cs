using SICAFIN.Domain.Aportes;

namespace SICAFIN.Application.Aportes;

internal static class AportesMapper
{
    public static Dtos.MovimientoAporteDto ADto(MovimientoAporte m) => new(
        m.Tipo.ToString(), m.Certificados, m.ValorNominal, m.Total, m.Fecha, m.UsuarioId,
        m.Referencia, m.Banco, m.FechaValor, m.Ejercicio);

    public static Dtos.CuentaAporteDto ADto(CuentaAporte c) => new(
        c.Id, c.NumeroCuenta, c.ClienteId, c.ProductoAporteId, c.SucursalId,
        c.ValorNominal, c.Certificados, c.Total, c.Estado.ToString(), c.FechaApertura,
        c.Movimientos.Select(ADto).ToList().AsReadOnly(), c.ExcedentePorPagar);
}
