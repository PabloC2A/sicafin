using SICAFIN.Domain.Caja;

namespace SICAFIN.Application.Caja;

internal static class CajaMapper
{
    public static Dtos.CajaDto ADto(Domain.Caja.Caja c) => new(
        c.Id, c.Nombre, c.Descripcion, c.SucursalId, c.Activa,
        c.VigenteDesde, c.VigenteHasta);

    public static Dtos.MovimientoCajaDto ADto(MovimientoCaja m) => new(
        m.Tipo.ToString(), m.Monto, m.Efecto, m.Fecha, m.Descripcion, m.UsuarioId)
        { FechaValor = m.FechaValor };

    public static Dtos.TurnoCajaDto ADto(TurnoCaja t) => new(
        t.Id, t.CajaId, t.PersonalId, t.AperturaEn, t.AbiertoPor,
        t.SaldoInicial, t.SaldoSistema, t.Estado.ToString(),
        t.CierreEn, t.CerradoPor, t.SaldoConteo, t.Diferencia,
        t.Movimientos.Select(ADto).ToList().AsReadOnly())
        { OperadorUsuario = t.OperadorUsuario };
}
