using SICAFIN.Domain.Common;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Tests.Domain;

/// <summary>
/// Tipo de contabilidad del producto de ahorro: hoy solo Caja. Ninguna dejaría dinero sin asiento
/// y los devengos esperan al motor de interés (fase 6).
/// </summary>
public sealed class TipoContabilidadProductoTests
{
    [Fact]
    public void Producto_SinIndicarTipo_NaceConCaja()
    {
        var producto = ProductoAhorro.Crear("Vista", "VIST", TipoProductoAhorro.Vista, 2m);

        Assert.Equal(TipoContabilidadAhorro.Caja, producto.TipoContabilidad);
    }

    [Fact]
    public void Producto_CajaExplicita_SeAcepta()
    {
        var producto = ProductoAhorro.Crear("Vista", "VIST", TipoProductoAhorro.Vista, 2m,
            tipoContabilidad: TipoContabilidadAhorro.Caja);

        Assert.Equal(TipoContabilidadAhorro.Caja, producto.TipoContabilidad);
    }

    [Theory]
    [InlineData(TipoContabilidadAhorro.Ninguna, "no puede operar sin contabilidad")]
    [InlineData(TipoContabilidadAhorro.DevengoPeriodico, "aún no está habilitado")]
    public void Producto_TipoNoAdmitido_Lanza(TipoContabilidadAhorro contabilidad, string motivo)
    {
        var ex = Assert.Throws<DomainException>(() =>
            ProductoAhorro.Crear("Vista", "VIST", TipoProductoAhorro.Vista, 2m, tipoContabilidad: contabilidad));

        Assert.Contains(motivo, ex.Message);
    }

    [Fact]
    public void Producto_ValorFueraDelEnum_Lanza()
    {
        var ex = Assert.Throws<DomainException>(() =>
            ProductoAhorro.Crear("Vista", "VIST", TipoProductoAhorro.Vista, 2m,
                tipoContabilidad: (TipoContabilidadAhorro)99));

        Assert.Contains("no válido", ex.Message);
    }
}
