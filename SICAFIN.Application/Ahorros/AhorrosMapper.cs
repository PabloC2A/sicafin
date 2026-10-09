using SICAFIN.Domain.Ahorros;

namespace SICAFIN.Application.Ahorros;

internal static class AhorrosMapper
{
    public static Dtos.MovimientoAhorroDto ADto(MovimientoAhorro m) => new(
        m.Tipo.ToString(), m.Monto, m.Fecha, m.UsuarioId, m.TurnoId, m.MedioPagoId,
        m.Referencia, m.Banco, m.Descripcion);

    public static Dtos.CuentaAhorroDto ADto(CuentaAhorro c) => new(
        c.Id, c.NumeroCuenta, c.ClienteId, c.ProductoAhorroId, c.SucursalId,
        c.TasaPactada, c.Saldo, c.Estado.ToString(), c.FechaApertura, c.FechaUltimoInteres,
        c.PlazoDias, c.FechaVencimiento,
        c.Movimientos.Select(ADto).ToList().AsReadOnly(),
        c.RetieneImpuesto, c.GrupoImpuestoId);
}
