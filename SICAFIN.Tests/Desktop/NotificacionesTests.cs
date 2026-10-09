using System.Globalization;
using Avalonia.Media;
using SICAFIN.Desktop.Navigation.Models;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Converters;

namespace SICAFIN.Tests.Desktop;

/// <summary>
/// P5 pulidos: toasts de 4 estados y converters de apariencia del tablero.
/// </summary>
public sealed class NotificacionesTests
{
    [Fact]
    public void MostrarInformacion_PublicaAvisoInformativo()
    {
        using var store = new NavigationStore();

        store.MostrarInformacion("Turno por cerrar.");

        Assert.True(store.HayNotificacionAbierta);
        Assert.Equal(TipoNotificacion.Informacion, store.TipoNotificacionActual);
        Assert.False(store.EsNotificacionExitosa);
        Assert.Equal("Turno por cerrar.", store.MensajeNotificacion);
    }

    [Fact]
    public void MostrarAdvertencia_PublicaAdvertencia()
    {
        using var store = new NavigationStore();

        store.MostrarAdvertencia("Quedan 5 minutos.");

        Assert.Equal(TipoNotificacion.Advertencia, store.TipoNotificacionActual);
        Assert.Equal("Atención", store.TituloNotificacion);
    }

    [Fact]
    public void MostrarExito_MarcaExitoCompatible()
    {
        using var store = new NavigationStore();

        store.MostrarExito("Listo.");

        Assert.Equal(TipoNotificacion.Exito, store.TipoNotificacionActual);
        Assert.True(store.EsNotificacionExitosa);
    }

    [Fact]
    public void LimpiarNotificacion_CierraElAviso()
    {
        using var store = new NavigationStore();
        store.MostrarInformacion("Hola.");

        store.LimpiarNotificacion();

        Assert.False(store.HayNotificacionAbierta);
    }

    [Fact]
    public void Apariencia_InfoSurface_UsaAzulClaro()
    {
        HeadlessAvalonia.Ejecutar(() =>
        {
            var app = Avalonia.Application.Current!;
            var previousTheme = app.RequestedThemeVariant;
            app.RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Light;
            try
            {

                var resultado = TipoNotificacionAPincelConverter.Instancia.Convert(
                    TipoNotificacion.Informacion, typeof(object), "Surface", CultureInfo.InvariantCulture);

                var pincel = Assert.IsType<SolidColorBrush>(resultado);
                Assert.Equal(Color.Parse("#E8F0FE"), pincel.Color);

            }
            finally { app.RequestedThemeVariant = previousTheme; }

        });
    }

    [Fact]
    public void Apariencia_AdvertenciaAcento_UsaAmbarOscuro()
    {
        HeadlessAvalonia.Ejecutar(() =>
        {
            var app = Avalonia.Application.Current!;
            var previousTheme = app.RequestedThemeVariant;
            app.RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Light;
            try
            {

                var resultado = TipoNotificacionAPincelConverter.Instancia.Convert(
                    TipoNotificacion.Advertencia, typeof(object), "Acento", CultureInfo.InvariantCulture);

                var pincel = Assert.IsType<SolidColorBrush>(resultado);
                Assert.Equal(Color.Parse("#92400E"), pincel.Color);

            }
            finally { app.RequestedThemeVariant = previousTheme; }

        });
    }

    [Fact]
    public void Hex_Valido_DevuelvePincel()
    {
        HeadlessAvalonia.Ejecutar(() =>
        {
            var app = Avalonia.Application.Current!;
            var previousTheme = app.RequestedThemeVariant;
            app.RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Light;
            try
            {

                var resultado = HexAPincelConverter.Instancia.Convert(
                    "#2E8B57", typeof(object), null, CultureInfo.InvariantCulture);

                var pincel = Assert.IsType<SolidColorBrush>(resultado);
                Assert.Equal(Color.Parse("#2E8B57"), pincel.Color);

            }
            finally { app.RequestedThemeVariant = previousTheme; }

        });
    }

    [Fact]
    public void Hex_Invalido_CaeAGrisNeutro()
    {
        HeadlessAvalonia.Ejecutar(() =>
        {
            var app = Avalonia.Application.Current!;
            var previousTheme = app.RequestedThemeVariant;
            app.RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Light;
            try
            {

                var resultado = HexAPincelConverter.Instancia.Convert(
                    "no-es-hex", typeof(object), null, CultureInfo.InvariantCulture);

                var pincel = Assert.IsType<SolidColorBrush>(resultado);
                Assert.Equal(Color.Parse("#8FA5BC"), pincel.Color);

            }
            finally { app.RequestedThemeVariant = previousTheme; }

        });
    }

    [Fact]
    public void Proporcion_MitadDelMaximo_MitadDeAltura()
    {
        var resultado = ProporcionConverter.Instancia.Convert(
            [100.0, 200.0], typeof(double), "180", CultureInfo.InvariantCulture);

        Assert.Equal(90.0, resultado);
    }

    [Fact]
    public void Proporcion_MaximoCero_DevuelveCero()
    {
        var resultado = ProporcionConverter.Instancia.Convert(
            [100.0, 0.0], typeof(double), "180", CultureInfo.InvariantCulture);

        Assert.Equal(0.0, resultado);
    }
}
