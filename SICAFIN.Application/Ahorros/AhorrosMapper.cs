using SICAFIN.Application.Productos;
using SICAFIN.Domain.Ahorros;

namespace SICAFIN.Application.Ahorros;

internal static class AhorrosMapper
{
    public static Dtos.MovimientoAhorroDto ADto(MovimientoAhorro m, bool reversado = false) => new(
        m.Tipo.ToString(), m.Monto, m.Fecha, m.UsuarioId, m.TurnoId, m.MedioPagoId,
        m.Referencia, m.Banco, m.Descripcion,
        m.FechaValor, m.SaldoPosterior, m.MontoSobregiro, m.OperacionId, m.Id, m.ReversaMovimientoId, reversado);

    public static Dtos.CuentaAhorroDto ADto(CuentaAhorro c) => new(
        c.Id, c.NumeroCuenta, c.ClienteId, c.ProductoAhorroId, c.SucursalId,
        c.TasaPactada, c.Saldo, c.Estado.ToString(), c.FechaApertura, c.FechaUltimoInteres,
        c.PlazoDias, c.FechaVencimiento,
        c.Movimientos.Select(m => ADto(m, c.EstaReversado(m.Id))).ToList().AsReadOnly(),
        c.RetieneImpuesto, c.GrupoImpuestoId,
        c.FechaSolicitud, c.FechaAprobacion, c.AprobadaPor, c.FechaCierre, c.MotivoCierre, c.BloqueadaHasta,
        TerminosAhorroMapper.ADto(c.Terminos), c.Terminos.SaldoMinimoApertura, c.SaldoDisponible,
        c.BloqueoDeCreditos, c.BloqueoDeDebitos, c.MotivoBloqueoDeCreditos, c.MotivoBloqueoDeDebitos,
        c.FondosRetenidos,
        c.Retenciones.Select(r => new Dtos.RetencionDeFondosDto(
            r.Id, r.Monto, r.Motivo, r.Gravamen, r.Fecha, r.UsuarioId, r.FechaLiberacion, r.LiberadaPor, r.EstaVigente))
            .ToList().AsReadOnly(),
        c.Actividad.ToString(), c.FechaUltimaActividad);

    public static Dtos.CargoCuentaAhorroDto ADto(CargoCuentaAhorro c) => new(
        c.Id, c.CuentaId, c.CargoId, c.Nombre, c.Momento.ToString(), c.TipoCalculo.ToString(), c.EsMulta,
        c.Valor, c.FechaVencimiento, c.MesCobro, c.DiaCobro, c.Intervalo,
        c.MontoPendiente, c.MontoPagado, c.MontoExonerado, c.Estado.ToString(), c.FechaInactivacion,
        c.Abonos.Select(a => new Dtos.AbonoCargoCuentaDto(
            a.Tipo.ToString(), a.Monto, a.Fecha, a.FechaValor, a.UsuarioId, a.Motivo)).ToList().AsReadOnly());
}
