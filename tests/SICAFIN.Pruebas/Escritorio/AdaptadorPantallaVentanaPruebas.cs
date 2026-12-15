using Avalonia;
using Avalonia.Controls;
using SICAFIN.Escritorio;
using Xunit;

namespace SICAFIN.Pruebas.Escritorio;

/// <summary>
/// Pruebas unitarias de <see cref="AdaptadorPantallaVentana"/> para validar la adaptación
/// de dimensiones, límites mínimos, centrado multimonitor y colapso de barra lateral
/// en distintas resoluciones y factores de escala DPI.
/// </summary>
public sealed class AdaptadorPantallaVentanaPruebas
{
    [Fact]
    public void PantallaFullHdAl100_AbreNormalCentradaConTopeErgonomicoYBarraExpandida()
    {
        var areaTrabajo = new PixelRect(0, 0, 1920, 1040);

        var geo = AdaptadorPantallaVentana.CalcularParaVentanaPrincipal(areaTrabajo, escala: 1.0);

        Assert.Equal(WindowState.Normal, geo.EstadoInicial);
        Assert.Equal(AdaptadorPantallaVentana.AnchoMaximoInicialPrincipalDip, geo.AnchoDip);
        Assert.Equal(AdaptadorPantallaVentana.AltoMaximoInicialPrincipalDip, geo.AltoDip);
        Assert.Equal(AdaptadorPantallaVentana.AnchoMinimoObjetivoPrincipalDip, geo.AnchoMinimoDip);
        Assert.Equal(AdaptadorPantallaVentana.AltoMinimoObjetivoPrincipalDip, geo.AltoMinimoDip);
        Assert.False(geo.ColapsarBarraLateral);
        Assert.Equal(new PixelPoint(240, 70), geo.PosicionCentrada);
    }

    [Fact]
    public void PantallaFullHdAl150_AbreMaximizadaSinDesbordarAreaDeTrabajo()
    {
        // 1920x1040 físicos al 150% equivalen a 1280x693.3 DIPs (como laptop moderna en Windows)
        var areaTrabajo = new PixelRect(0, 0, 1920, 1040);

        var geo = AdaptadorPantallaVentana.CalcularParaVentanaPrincipal(areaTrabajo, escala: 1.5);

        Assert.Equal(WindowState.Maximized, geo.EstadoInicial);
        Assert.True(geo.AnchoDip <= 1280);
        Assert.True(geo.AltoDip <= 693);
        Assert.True(geo.AnchoMinimoDip <= geo.AnchoDip);
        Assert.True(geo.AltoMinimoDip <= geo.AltoDip);
        Assert.False(geo.ColapsarBarraLateral);
    }

    [Fact]
    public void Laptop1366x768_AbreMaximizadaYNoSuperaAltoDisponible()
    {
        var areaTrabajo = new PixelRect(0, 0, 1366, 728);

        var geo = AdaptadorPantallaVentana.CalcularParaVentanaPrincipal(areaTrabajo, escala: 1.0);

        Assert.Equal(WindowState.Maximized, geo.EstadoInicial);
        Assert.True(geo.AnchoDip <= 1366);
        Assert.True(geo.AltoDip <= 728);
        Assert.Equal(AdaptadorPantallaVentana.AnchoMinimoObjetivoPrincipalDip, geo.AnchoMinimoDip);
        Assert.Equal(AdaptadorPantallaVentana.AltoMinimoObjetivoPrincipalDip, geo.AltoMinimoDip);
    }

    [Fact]
    public void PantallaPequena1024x600_ReduceMinimosYColapsaBarraLateralAutomaticamente()
    {
        var areaTrabajo = new PixelRect(0, 0, 1024, 560);

        var geo = AdaptadorPantallaVentana.CalcularParaVentanaPrincipal(areaTrabajo, escala: 1.0);

        Assert.Equal(WindowState.Maximized, geo.EstadoInicial);
        Assert.True(geo.ColapsarBarraLateral);
        Assert.True(geo.AltoMinimoDip <= 528);
        Assert.True(geo.AnchoDip <= 1024);
        Assert.True(geo.AltoDip <= 560);
    }

    [Fact]
    public void Monitor4KAl150_RespetaTopeErgonomicoSinEstirarseEnExceso()
    {
        var areaTrabajo = new PixelRect(0, 0, 3840, 2100);

        var geo = AdaptadorPantallaVentana.CalcularParaVentanaPrincipal(areaTrabajo, escala: 1.5);

        Assert.Equal(WindowState.Normal, geo.EstadoInicial);
        Assert.Equal(1440, geo.AnchoDip);
        Assert.Equal(900, geo.AltoDip);
        Assert.False(geo.ColapsarBarraLateral);
    }

    [Fact]
    public void MonitorSecundarioDesplazado_CentraVentanaDentroDelMonitorSecundario()
    {
        var areaSecundario = new PixelRect(1920, 0, 1920, 1040);

        var geo = AdaptadorPantallaVentana.CalcularParaVentanaPrincipal(areaSecundario, escala: 1.0);

        Assert.Equal(new PixelPoint(1920 + 240, 70), geo.PosicionCentrada);
    }

    [Fact]
    public void DialogoEnPantallaPequena_SeAcotaAl88PorCientoDelAreaDisponible()
    {
        var areaPequena = new PixelRect(0, 0, 800, 560);

        var geo = AdaptadorPantallaVentana.CalcularParaDialogo(
            areaPequena,
            escala: 1.0,
            anchoDeseadoDip: 760,
            altoDeseadoDip: 600,
            anchoMinimoDeseadoDip: 480,
            altoMinimoDeseadoDip: 380);

        Assert.True(geo.AnchoDip <= 704);
        Assert.True(geo.AltoDip <= 492);
        Assert.True(geo.AnchoMinimoDip <= geo.AnchoDip);
        Assert.True(geo.AltoMinimoDip <= geo.AltoDip);
    }
}
