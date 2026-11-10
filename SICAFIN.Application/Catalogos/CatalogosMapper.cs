using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Application.Catalogos;

internal static class CatalogosMapper
{
    public static Dtos.ConfiguracionDto ADto(ConfiguracionSistema c) => new(
        c.Id, c.Clave, c.Valor, c.Descripcion, c.Habilitada);

    public static Dtos.MedioPagoDto ADto(MedioPago m) => new(
        m.Id, m.Nombre, m.Descripcion, m.EsEfectivo, m.Orden, m.Activo);

    public static Dtos.CargoDto ADto(Cargo c) => new(
        c.Id, c.Nombre, c.Monto, c.AplicaA.ToString(), c.Momento.ToString(),
        c.EsMulta, c.Descripcion, c.Activo, c.TipoCalculo.ToString(),
        c.MesCobro, c.DiaCobro, c.Intervalo, c.CuentaIngresoCodigo);

    public static Dtos.FeriadoDto ADto(Feriado f) => new(
        f.Id, f.Nombre, f.Desde, f.Hasta, f.TrasladaVencimientoA, f.Descripcion, f.Activo);

    public static Dtos.MonedaDto ADto(Moneda m) => new(
        m.Id, m.Codigo, m.Nombre, m.Decimales, m.Multiplo, m.Activa);

    public static Dtos.FondoDto ADto(Fondo f) => new(
        f.Id, f.Nombre, f.Descripcion, f.Activo);

    public static Dtos.TramoImpuestoDto ADto(TramoImpuesto t) => new(
        t.Nombre, t.Porcentaje, t.VigenteDesde, t.VigenteHasta,
        t.CuentaDebeCodigo, t.CuentaHaberCodigo);

    public static Dtos.GrupoImpuestoDto ADto(GrupoImpuesto g) => new(
        g.Id, g.Nombre, g.Descripcion, g.Activo,
        g.Tramos.Select(ADto).ToList().AsReadOnly());

    public static Dtos.CanastaMoraDto ADto(CanastaMora c) => new(
        c.Id, c.Codigo, c.Nombre, c.Descripcion, c.Orden);

    public static Dtos.RangoMoraDto ADto(RangoMora r) => new(
        r.Id, r.Codigo, r.Nombre, r.DiasDesde, r.DiasHasta,
        r.ProvisionPorcentaje, r.CanastaId);

    public static Dtos.CalendarioDto ADto(CalendarioLaboral c) => new(
        c.Id, c.Lunes, c.Martes, c.Miercoles, c.Jueves, c.Viernes,
        c.Sabado, c.Domingo, c.TrasladaVencimiento);

    public static Dtos.PropiedadServicioDto ADto(PropiedadServicioExterno p) => new(
        p.Clave, p.ValorVisible, p.EsSecreto);

    public static Dtos.ParametroProcesoDto ADto(ParametroProceso p) => new(
        p.Nombre, p.Valor, p.Descripcion);

    public static Dtos.ServicioExternoDto ADto(ServicioExterno s) => new(
        s.Id, s.Nombre, s.Tipo.ToString(), s.Endpoint, s.Parametros, s.Habilitado,
        s.Propiedades.Select(ADto).ToList().AsReadOnly());

    public static Dtos.ProcesoProgramadoDto ADto(ProcesoProgramado p) => new(
        p.Id, p.Nombre, p.Descripcion, p.ExpresionCron, p.Activo,
        p.UltimaEjecucion, p.ProximaEjecucion,
        p.Parametros.Select(ADto).ToList().AsReadOnly());

    public static Dtos.EjecucionProcesoDto ADto(EjecucionProceso e) => new(
        e.Id, e.ProcesoId, e.Inicio, e.Fin, e.Estado.ToString(), e.Error, e.Parametros);

    public static Dtos.ResumenAnualDto ADto(ResumenAnual r) => new(
        r.Id, r.Anio, r.CuentaCodigo, r.OficinaCodigo, r.MonedaCodigo,
        r.Debe, r.Haber, r.SaldoCierre);
}
