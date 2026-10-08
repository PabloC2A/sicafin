using SICAFIN.Domain.Productos;

namespace SICAFIN.Tests.Domain;

/// <summary>
/// Nivel 3: catálogos de productos financieros.
/// </summary>
public sealed class ProductosTests
{
    [Fact]
    public void Ahorro_PlazoFijoSinPlazo_Lanza()
    {
        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            ProductoAhorro.Crear("PF", TipoProductoAhorro.PlazoFijo, 6m));
    }

    [Fact]
    public void Ahorro_VistaConPlazo_Lanza()
    {
        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            ProductoAhorro.Crear("Vista", TipoProductoAhorro.Vista, 2m, plazoMeses: 6));
    }

    [Fact]
    public void Ahorro_TasaNegativa_Lanza()
    {
        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            ProductoAhorro.Crear("Vista", TipoProductoAhorro.Vista, -1m));
    }

    [Fact]
    public void Ahorro_OkEmiteEvento()
    {
        var producto = ProductoAhorro.Crear("Vista", TipoProductoAhorro.Vista, 2.5m, saldoMinimoApertura: 10m);

        Assert.True(producto.Activo);
        Assert.IsType<SICAFIN.Domain.Productos.Eventos.ProductoAhorroCreado>(Assert.Single(producto.Eventos));
    }

    [Fact]
    public void Ahorro_TramosTasa_PorSaldoConBasePorDefecto()
    {
        var producto = ProductoAhorro.Crear("Vista", TipoProductoAhorro.Vista, 1.5m);
        producto.AgregarTramoTasa(0m, 999.99m, 1.250m);
        producto.AgregarTramoTasa(1000m, null, 2.750m);

        Assert.Equal(1.250m, producto.TasaPara(500m));
        Assert.Equal(2.750m, producto.TasaPara(5000m));
        Assert.Equal(1.5m, ProductoAhorro.Crear("Simple", TipoProductoAhorro.Vista, 1.5m).TasaPara(999999m));
    }

    [Fact]
    public void Ahorro_TramoTasa_TraslapadoOCuatroDecimales_Lanza()
    {
        var producto = ProductoAhorro.Crear("Vista", TipoProductoAhorro.Vista, 1.5m);
        producto.AgregarTramoTasa(0m, 999.99m, 1.25m);

        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            producto.AgregarTramoTasa(500m, 2000m, 2m));
        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            producto.AgregarTramoTasa(1000m, null, 2.1234m));
    }

    [Fact]
    public void Credito_MaximoMenorMinimo_Lanza()
    {
        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            ProductoCredito.Crear("Ordinario", 18m, 1000m, 500m, 24));
    }

    [Fact]
    public void Credito_OkYActualizar()
    {
        var producto = ProductoCredito.Crear("Ordinario", 18m, 100m, 5000m, 24, tasaMoraAnual: 6m, requiereGarante: true);

        Assert.True(producto.RequiereGarante);
        producto.Actualizar(16m, 100m, 5000m, 36, 5m);
        Assert.Equal(16m, producto.TasaInteresAnual);
        Assert.Equal(36, producto.PlazoMaximoMeses);
    }

    [Fact]
    public void Aporte_ValorCero_Lanza()
    {
        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            ProductoAporte.Crear("Certificados", 0m));
    }

    [Fact]
    public void Aporte_OkEmiteEvento()
    {
        var producto = ProductoAporte.Crear("Certificados", 10m, minimoCertificados: 5);

        Assert.Equal(10m, producto.ValorNominal);
        Assert.IsType<SICAFIN.Domain.Productos.Eventos.ProductoAporteCreado>(Assert.Single(producto.Eventos));
    }

    [Fact]
    public void Producto_SaldoMinimoYCoberturaTresDecimales_Lanzan()
    {
        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() => ProductoAhorro.Crear("Vista",
            TipoProductoAhorro.Vista, 2m, saldoMinimoApertura: 5.001m));
        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() => ProductoCredito.Crear("Consumo",
            18m, 100m, 5000m, 24, coberturaMinimaPorcentaje: 120.005m));
    }
}
