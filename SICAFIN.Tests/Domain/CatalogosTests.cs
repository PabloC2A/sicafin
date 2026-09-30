using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Tests.Domain;

/// <summary>
/// Nivel 0: configuraciones, medios de pago y cargos base.
/// </summary>
public sealed class CatalogosTests
{
    [Fact]
    public void CrearCargo_MontoCero_Lanza()
    {
        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            Cargo.Crear("Inscripción", 0m, AplicaCargoA.Cliente, MomentoCargo.Inscripcion));
    }

    [Fact]
    public void CrearCargo_TresDecimales_Lanza()
    {
        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            Cargo.Crear("Multa", 2.555m, AplicaCargoA.Cliente, MomentoCargo.Manual, esMulta: true));
    }

    [Fact]
    public void CrearCargo_OkYDesactivar()
    {
        var cargo = Cargo.Crear("Inscripción", 5m, AplicaCargoA.Cliente, MomentoCargo.Inscripcion);

        Assert.True(cargo.Activo);
        cargo.Desactivar();
        Assert.False(cargo.Activo);
    }

    [Fact]
    public void Configuracion_ClaveSeNormalizaYActualiza()
    {
        var config = ConfiguracionSistema.Crear("moneda", "USD", "Moneda única");
        Assert.Equal("MONEDA", config.Clave);

        config.Actualizar("USD", "Actualizada");
        Assert.Equal("USD", config.Valor);
    }

    [Fact]
    public void MedioPago_Desactivar_Ok()
    {
        var medio = MedioPago.Crear("Efectivo", esEfectivo: true, orden: 1);

        Assert.True(medio.Activo);
        medio.Desactivar();
        Assert.False(medio.Activo);
    }

    [Fact]
    public void CrearMoneda_CodigoCorto_Lanza()
    {
        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() => Moneda.Crear("US", "Dólar"));
    }

    [Fact]
    public void CrearMoneda_Ok()
    {
        var moneda = Moneda.Crear("usd", "Dólar de EE.UU.");
        Assert.Equal("USD", moneda.Codigo);
        Assert.Equal(2, moneda.Decimales);
        Assert.True(moneda.Activa);
    }

    [Fact]
    public void CrearFondo_NombreVacio_Lanza()
    {
        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() => Fondo.Crear("  "));
    }

    [Fact]
    public void CrearResumen_AnioInvalido_Lanza()
    {
        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            ResumenAnual.Crear(1999, "2.1.01", "01", "USD", 100m, 40m));
    }

    [Fact]
    public void CrearResumen_SaldoEsDebeMenosHaber()
    {
        var resumen = ResumenAnual.Crear(2025, "2.1.01.35.05", "01", "USD", 120000m, 30000m);
        Assert.Equal(90000m, resumen.SaldoCierre);
    }
}
