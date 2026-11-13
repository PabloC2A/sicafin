using SICAFIN.Domain.Productos;

namespace SICAFIN.Application.Productos;

internal static class ProductosMapper
{
    public static Dtos.ProductoAhorroDto ADto(ProductoAhorro p) => new(
        p.Id, p.Nombre, p.Descripcion, p.Tipo.ToString(), p.TasaInteresAnual,
        p.SaldoMinimoApertura, p.PlazoMeses, p.Activo, p.TipoContabilidad.ToString(),
        p.RetieneImpuesto, p.GrupoImpuestoId, p.Cargos.Select(c => c.CargoId).ToList().AsReadOnly(),
        p.NombreCorto, TerminosAhorroMapper.ADto(p.Terminos), TerminosAhorroMapper.ADto(p.Inactividad),
        p.Estado.ToString());

    public static Dtos.ProductoCreditoDto ADto(ProductoCredito p) => new(
        p.Id, p.Nombre, p.Descripcion, p.TasaInteresAnual, p.TasaMoraAnual,
        p.MontoMinimo, p.MontoMaximo, p.PlazoMaximoMeses, p.RequiereGarante, p.Activo,
        p.BaseMoraAnualDias, p.Estado.ToString(), p.DevengaInteres);

    public static Dtos.ProductoAporteDto ADto(ProductoAporte p) => new(
        p.Id, p.Nombre, p.Descripcion, p.ValorNominal, p.MinimoCertificados, p.Activo, p.Estado.ToString());
}
