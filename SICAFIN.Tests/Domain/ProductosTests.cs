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
            ProductoAhorro.Crear("PF", "PF", TipoProductoAhorro.PlazoFijo, 6m));
    }

    [Fact]
    public void Ahorro_VistaConPlazo_Lanza()
    {
        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            ProductoAhorro.Crear("Vista", "VIST", TipoProductoAhorro.Vista, 2m, plazoMeses: 6));
    }

    [Fact]
    public void Ahorro_TasaNegativa_Lanza()
    {
        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            ProductoAhorro.Crear("Vista", "VIST", TipoProductoAhorro.Vista, -1m));
    }

    [Fact]
    public void Ahorro_OkEmiteEvento()
    {
        var producto = ProductoAhorro.Crear("Vista", "VIST", TipoProductoAhorro.Vista, 2.5m,
            terminos: TerminosAhorro.Crear(saldoMinimoApertura: 10m));

        Assert.True(producto.Activo);
        Assert.IsType<SICAFIN.Domain.Productos.Eventos.ProductoAhorroCreado>(Assert.Single(producto.Eventos));
    }

    [Theory]
    [InlineData("vist", "VIST")]
    [InlineData("  ah1 ", "AH1")]
    public void Ahorro_NombreCorto_SeGuardaEnMayusculasYSinEspacios(string entrada, string esperado)
    {
        var producto = ProductoAhorro.Crear("Vista", entrada, TipoProductoAhorro.Vista, 2m);

        Assert.Equal(esperado, producto.NombreCorto);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("ABCDE")]
    public void Ahorro_NombreCortoVacioOMuyLargo_Lanza(string nombreCorto)
    {
        var ex = Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            ProductoAhorro.Crear("Vista", nombreCorto, TipoProductoAhorro.Vista, 2m));

        Assert.Contains("nombre corto", ex.Message);
    }

    [Fact]
    public void Ahorro_NombreYDescripcionMuyLargos_Lanzan()
    {
        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            ProductoAhorro.Crear(new string('N', 101), "VIST", TipoProductoAhorro.Vista, 2m));
        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            ProductoAhorro.Crear("Vista", "VIST", TipoProductoAhorro.Vista, 2m, descripcion: new string('D', 501)));
        Assert.Equal(500,
            ProductoAhorro.Crear("Vista", "VIST", TipoProductoAhorro.Vista, 2m, descripcion: new string('D', 500))
                .Descripcion!.Length);
    }

    [Fact]
    public void Ahorro_SinTerminos_TomaLosPorDefecto()
    {
        var producto = ProductoAhorro.Crear("Vista", "VIST", TipoProductoAhorro.Vista, 2m);

        Assert.Equal(TerminosAhorro.PorDefecto, producto.Terminos);
        Assert.Equal(0m, producto.SaldoMinimoApertura);
        Assert.Equal(InactividadAhorro.Ninguna, producto.Inactividad);
    }

    [Fact]
    public void Ahorro_Terminos_SonUnaCopiaPropiaDelProducto()
    {
        // EF no admite que dos duenos compartan el mismo objeto de valor: cada producto guarda el suyo.
        var terminos = TerminosAhorro.Crear(saldoMinimoApertura: 25m);
        var uno = ProductoAhorro.Crear("Uno", "UNO", TipoProductoAhorro.Vista, 2m, terminos: terminos);
        var otro = ProductoAhorro.Crear("Otro", "OTRO", TipoProductoAhorro.Vista, 2m, terminos: terminos);

        Assert.Equal(terminos, uno.Terminos);
        Assert.NotSame(terminos, uno.Terminos);
        Assert.NotSame(uno.Terminos, otro.Terminos);
    }

    [Fact]
    public void Ahorro_Actualizar_CambiaDatosTasaTerminosEInactividadJuntos()
    {
        var producto = ProductoAhorro.Crear("Vista", "VIST", TipoProductoAhorro.Vista, 2m);

        producto.Actualizar("Vista plus", "vip", "Para socios", 3.5m,
            TerminosAhorro.Crear(abono: PeriodoAbono.Trimestral, saldoMinimoApertura: 50m),
            InactividadAhorro.Crear(true, 90, 180, 365));

        Assert.Equal("Vista plus", producto.Nombre);
        Assert.Equal("VIP", producto.NombreCorto);
        Assert.Equal("Para socios", producto.Descripcion);
        Assert.Equal(3.5m, producto.TasaInteresAnual);
        Assert.Equal(PeriodoAbono.Trimestral, producto.Terminos.Abono);
        Assert.Equal(50m, producto.SaldoMinimoApertura);
        Assert.True(producto.Inactividad.SeguimientoActivo);
    }

    [Fact]
    public void Ahorro_Actualizar_GuardaCopiasDeLosTerminosYDeLaInactividad()
    {
        // Quien llama conserva su instancia y el producto la suya: EF no admite compartir un objeto de valor.
        var producto = ProductoAhorro.Crear("Vista", "VIST", TipoProductoAhorro.Vista, 2m);
        var terminos = TerminosAhorro.Crear(abono: PeriodoAbono.Anual);
        var inactividad = InactividadAhorro.Crear(true, 30, 60, 90);

        producto.Actualizar("Vista", "VIST", null, 2m, terminos, inactividad);

        Assert.Equal(terminos, producto.Terminos);
        Assert.NotSame(terminos, producto.Terminos);
        Assert.Equal(inactividad, producto.Inactividad);
        Assert.NotSame(inactividad, producto.Inactividad);
    }

    [Fact]
    public void Ahorro_Actualizar_ConUnDatoInvalido_NoDejaNadaCambiado()
    {
        var producto = ProductoAhorro.Crear("Vista", "VIST", TipoProductoAhorro.Vista, 2m,
            terminos: TerminosAhorro.Crear(saldoMinimoApertura: 10m));

        // La tasa es lo ultimo que se valida: ningun dato anterior debe quedar asignado.
        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            producto.Actualizar("Otro nombre", "OTRO", "Otra", 101m, TerminosAhorro.Crear(saldoMinimoApertura: 99m),
                InactividadAhorro.Ninguna));

        Assert.Equal("Vista", producto.Nombre);
        Assert.Equal("VIST", producto.NombreCorto);
        Assert.Null(producto.Descripcion);
        Assert.Equal(2m, producto.TasaInteresAnual);
        Assert.Equal(10m, producto.SaldoMinimoApertura);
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
        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() => ProductoAhorro.Crear("Vista", "VIST",
            TipoProductoAhorro.Vista, 2m, terminos: TerminosAhorro.Crear(saldoMinimoApertura: 5.001m)));
        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() => ProductoCredito.Crear("Consumo",
            18m, 100m, 5000m, 24, coberturaMinimaPorcentaje: 120.005m));
    }
}
