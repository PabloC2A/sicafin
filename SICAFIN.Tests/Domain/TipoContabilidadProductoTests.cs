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
        var producto = ProductoAhorro.Crear("Vista", TipoProductoAhorro.Vista, 2m);

        Assert.Equal(TipoContabilidadAhorro.Caja, producto.TipoContabilidad);
    }

    [Fact]
    public void Producto_CajaExplicita_SeAcepta()
    {
        var producto = ProductoAhorro.Crear("Vista", TipoProductoAhorro.Vista, 2m,
            tipoContabilidad: TipoContabilidadAhorro.Caja);

        Assert.Equal(TipoContabilidadAhorro.Caja, producto.TipoContabilidad);
    }

    [Theory]
    [InlineData(TipoContabilidadAhorro.Ninguna)]
    [InlineData(TipoContabilidadAhorro.DevengoPeriodico)]
    public void Producto_TipoNoAdmitido_Lanza(TipoContabilidadAhorro contabilidad)
    {
        Assert.Throws<DomainException>(() =>
            ProductoAhorro.Crear("Vista", TipoProductoAhorro.Vista, 2m, tipoContabilidad: contabilidad));
    }

    [Fact]
    public void Producto_ValorFueraDelEnum_Lanza()
    {
        var ex = Assert.Throws<DomainException>(() =>
            ProductoAhorro.Crear("Vista", TipoProductoAhorro.Vista, 2m,
                tipoContabilidad: (TipoContabilidadAhorro)99));

        Assert.Contains("no válido", ex.Message);
    }
}
