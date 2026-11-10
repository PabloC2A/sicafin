using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Ahorros;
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

        Assert.False(producto.Activo); // nace sin habilitar: opera cuando tiene sus roles contables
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

    // ---- Depósito: las reglas de FixedDepositProduct, no las de la libreta -----------------

    private static ProductoAhorro Deposito(TerminosAhorro? terminos = null, InactividadAhorro? inactividad = null) =>
        ProductoAhorro.Crear("DPF", "DPF", TipoProductoAhorro.PlazoFijo, 6m, 12, terminos: terminos,
            inactividad: inactividad);

    [Fact]
    public void Deposito_ConTerminosPropiosDeLaLibreta_NoSeCrea()
    {
        var ex = Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            Deposito(TerminosAhorro.Crear(permiteSobregiro: true, limiteSobregiro: 100m)));

        Assert.Contains("sobregiro", ex.Message);
        Assert.Contains("PlazoFijo", ex.Message);
    }

    [Fact]
    public void Deposito_ConSeguimientoDeInactividad_NoSeCrea()
    {
        var ex = Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            Deposito(inactividad: InactividadAhorro.Crear(true, 90, 180, 365)));

        Assert.Contains("inactividad", ex.Message);
    }

    [Fact]
    public void Deposito_ConTasaEnCero_NoSeCrea_AunqueUnaLibretaSi()
    {
        var ex = Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            ProductoAhorro.Crear("DPF", "DPF", TipoProductoAhorro.PlazoFijo, 0m, 12));

        Assert.Contains("tasa de interés mayor a cero", ex.Message);
        Assert.Equal(0m, ProductoAhorro.Crear("Vista", "VIST", TipoProductoAhorro.Vista, 0m).TasaInteresAnual);
    }

    [Fact]
    public void Deposito_ConElDepositoMinimoYElBloqueo_Vale()
    {
        var producto = Deposito(TerminosAhorro.Crear(
            saldoMinimoApertura: 100m, bloqueoFrecuencia: 3, bloqueoUnidad: UnidadBloqueo.Meses));

        Assert.Equal(100m, producto.SaldoMinimoApertura);
        Assert.Equal(3, producto.Terminos.BloqueoFrecuencia);
    }

    [Fact]
    public void Deposito_Actualizar_ConTerminosDeLibreta_NoDejaNadaCambiado()
    {
        var producto = Deposito(TerminosAhorro.Crear(saldoMinimoApertura: 100m));

        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            producto.Actualizar("DPF nuevo", "NUEV", "Otra", 7m, TerminosAhorro.Crear(permiteGravamen: true),
                InactividadAhorro.Ninguna));

        Assert.Equal("DPF", producto.Nombre);
        Assert.Equal(6m, producto.TasaInteresAnual);
        Assert.Equal(100m, producto.SaldoMinimoApertura);
        Assert.False(producto.Terminos.PermiteGravamen);
    }

    [Fact]
    public void Deposito_ActualizarLaTasaACero_Lanza_YConUnaTasaPositivaVale()
    {
        var producto = Deposito();

        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() => producto.ActualizarTasa(0m));
        Assert.Equal(6m, producto.TasaInteresAnual);

        producto.ActualizarTasa(7.5m);
        Assert.Equal(7.5m, producto.TasaInteresAnual);
    }

    [Fact]
    public void Libreta_ConservaSobregiroGravamenYTasaEnCero()
    {
        var producto = ProductoAhorro.Crear("Vista", "VIST", TipoProductoAhorro.Vista, 0m,
            terminos: TerminosAhorro.Crear(permiteSobregiro: true, limiteSobregiro: 50m, permiteGravamen: true,
                limiteGravamen: 100m),
            inactividad: InactividadAhorro.Crear(true, 30, 60, 90));

        Assert.True(producto.Terminos.PermiteSobregiro);
        Assert.True(producto.Inactividad.SeguimientoActivo);

        // También se puede dejar en cero después: la tasa positiva es solo de un depósito.
        var otra = ProductoAhorro.Crear("Otra vista", "OTRA", TipoProductoAhorro.Vista, 2m);
        otra.ActualizarTasa(0m);
        Assert.Equal(0m, otra.TasaInteresAnual);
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

    [Fact]
    public void ProductoCredito_HabilitarYDesactivar_Ok()
    {
        var p = ProductoCredito.Crear("Ord", 18m, 100m, 5000m, 24);
        Assert.False(p.Activo); // nace sin habilitar
        p.Habilitar();
        Assert.True(p.Activo);
        p.Habilitar(); // idempotente
        p.Desactivar("Fin de vigencia");
        Assert.False(p.Activo);
        p.Desactivar(); // idempotente
        p.Habilitar();
        Assert.True(p.Activo);
    }

    [Fact]
    public void ProductoCredito_Crear_Validaciones_Lanza()
    {
        Assert.Contains("El nombre del producto es obligatorio", Assert.Throws<DomainException>(() => ProductoCredito.Crear("  ", 18m, 100m, 5000m, 24)).Message);
        Assert.Contains("La tasa de interés debe estar entre", Assert.Throws<DomainException>(() => ProductoCredito.Crear("X", 101m, 100m, 5000m, 24)).Message);
        Assert.Contains("La tasa de interés admite máximo", Assert.Throws<DomainException>(() => ProductoCredito.Crear("X", 18.111m, 100m, 5000m, 24)).Message);
        Assert.Contains("La base anual de mora es", Assert.Throws<DomainException>(() => ProductoCredito.Crear("X", 18m, 100m, 5000m, 24, baseMoraAnualDias: 300)).Message);
        Assert.Contains("El monto mínimo debe ser mayor a cero", Assert.Throws<DomainException>(() => ProductoCredito.Crear("X", 18m, 0m, 5000m, 24)).Message);
        Assert.Contains("Los montos admiten máximo", Assert.Throws<DomainException>(() => ProductoCredito.Crear("X", 18m, 100.001m, 5000m, 24)).Message);
        Assert.Contains("El plazo máximo debe ser mayor a cero meses", Assert.Throws<DomainException>(() => ProductoCredito.Crear("X", 18m, 100m, 5000m, 0)).Message);
        Assert.Contains("La cobertura debe estar entre", Assert.Throws<DomainException>(() => ProductoCredito.Crear("X", 18m, 100m, 5000m, 24, coberturaMinimaPorcentaje: 600m)).Message);
        Assert.Contains("La cobertura admite máximo", Assert.Throws<DomainException>(() => ProductoCredito.Crear("X", 18m, 100m, 5000m, 24, coberturaMinimaPorcentaje: 1.111m)).Message);
    }

    [Fact]
    public void ProductoCredito_Actualizar_TasaMala_Lanza()
    {
        var p = ProductoCredito.Crear("Ord", 18m, 100m, 5000m, 24);
        Assert.Contains("La tasa de interés debe estar entre", Assert.Throws<DomainException>(() => p.Actualizar(-1m, 100m, 5000m, 24)).Message);
        Assert.Contains("La base anual de mora es", Assert.Throws<DomainException>(() => p.Actualizar(18m, 100m, 5000m, 24, baseMoraAnualDias: 300)).Message);
    }

    [Fact]
    public void ProductoAhorro_ActualizarDesactivarHabilitar_Ok()
    {
        var p = ProductoAhorro.Crear("Vista", "VIST", TipoProductoAhorro.Vista, 2.5m);
        p.ActualizarTasa(3m);
        Assert.Equal(3m, p.TasaInteresAnual);
        Assert.Contains("La tasa anual debe estar entre", Assert.Throws<DomainException>(() => p.ActualizarTasa(101m)).Message);
        Assert.False(p.Activo); // nace sin habilitar
        p.Habilitar();
        Assert.True(p.Activo);
        p.Desactivar("Fin");
        Assert.False(p.Activo);
        p.Desactivar();
        p.Habilitar();
        Assert.True(p.Activo);
        Assert.Contains("El nombre del producto es obligatorio", Assert.Throws<DomainException>(() => ProductoAhorro.Crear("  ", "PROD", TipoProductoAhorro.Vista, 2m)).Message);
        Assert.Contains("El saldo mínimo de apertura no puede ser negativo", Assert.Throws<DomainException>(() => ProductoAhorro.Crear("X", "X", TipoProductoAhorro.Vista, 2m, terminos: TerminosAhorro.Crear(saldoMinimoApertura: -1m))).Message);
    }

    [Fact]
    public void ProductoAporte_ActualizarHabilitarDesactivar_Ok()
    {
        var p = ProductoAporte.Crear("Aporte", 10m);
        Assert.False(p.Activo); // nace sin habilitar
        p.ActualizarValor(12m);
        Assert.Equal(12m, p.ValorNominal);
        p.Habilitar();
        Assert.True(p.Activo);
        p.Habilitar(); // idempotente
        p.Desactivar("Fin");
        Assert.False(p.Activo);
        p.Desactivar();
        p.Habilitar();
        Assert.True(p.Activo);
    }
}
