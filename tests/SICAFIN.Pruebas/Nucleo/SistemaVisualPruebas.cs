using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FluentAvalonia.Styling;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Nucleo;

[Trait("Categoria", "Escritorio")]
[Trait("Historia", "U-00")]
public sealed class SistemaVisualPruebas
{
    private static readonly string[] OpcionesIdentificacion = ["Cédula", "RUC"];

    [Fact]
    [Trait("Criterio", "U-00/CA-6")]
    public Task Aplicacion_MantieneTemaUnicoYRegistraSistemaVisualInstitucional() =>
        SesionAvalonia.Ejecutar(() =>
        {
            var aplicacion = Application.Current!;
            Assert.Single(aplicacion.Styles.OfType<FluentAvaloniaTheme>());
            Assert.Equal(ThemeVariant.Light, aplicacion.RequestedThemeVariant);

            var acento = ObtenerRecurso<Color>(aplicacion, "SystemAccentColor");
            Assert.Equal(Color.Parse("#5DC1B9"), acento);

            Assert.Equal(Color.Parse("#1B4965"), ObtenerPincel(aplicacion, "ColorPrimario").Color);
            Assert.Equal(Color.Parse("#5DC1B9"), ObtenerPincel(aplicacion, "ColorSecundario").Color);
            Assert.Equal(Color.Parse("#F4F7FA"), ObtenerPincel(aplicacion, "ColorSuperficiePagina").Color);
            Assert.Equal(Color.Parse("#123042"), ObtenerPincel(aplicacion, "ColorTextoPrimario").Color);
            Assert.Equal(Color.Parse("#B42318"), ObtenerPincel(aplicacion, "ColorError").Color);

            Assert.Equal(new Thickness(16), ObtenerRecurso<Thickness>(aplicacion, "Espacio16"));
            Assert.Equal(26d, ObtenerRecurso<double>(aplicacion, "TamanoTituloPagina"));
            Assert.Contains("Cascadia Mono", ObtenerRecurso<FontFamily>(aplicacion, "FuenteCodigo").Name, StringComparison.Ordinal);
            return true;
        });

    [Theory]
    [InlineData("ColorTextoPrimario", "ColorSuperficie")]
    [InlineData("ColorTextoPrimario", "ColorSuperficiePagina")]
    [InlineData("ColorTextoSecundario", "ColorSuperficie")]
    [InlineData("ColorTextoSecundario", "ColorSuperficiePagina")]
    [InlineData("ColorTextoAccionPrimaria", "ColorAccionPrimaria")]
    [InlineData("ColorSobrePrimario", "ColorAccionError")]
    [InlineData("ColorSobrePrimario", "ColorAccionExito")]
    [InlineData("ColorTextoError", "ColorSuperficieError")]
    [InlineData("ColorTextoAdvertencia", "ColorSuperficieAdvertencia")]
    [InlineData("ColorExitoOscuro", "ColorSuperficieExito")]
    [Trait("Criterio", "U-00/CA-6")]
    public Task PaletaInstitucional_CumpleContrasteMinimoWcagAa(string claveTexto, string claveFondo) =>
        SesionAvalonia.Ejecutar(() =>
        {
            var aplicacion = Application.Current!;
            var texto = ObtenerPincel(aplicacion, claveTexto).Color;
            var fondo = ObtenerPincel(aplicacion, claveFondo).Color;

            var contraste = RelacionContraste(texto, fondo);

            Assert.True(contraste >= 4.5,
                $"El par {claveTexto} ({texto}) sobre {claveFondo} ({fondo}) obtuvo contraste {contraste:F2}:1 (< 4.5:1).");
            return true;
        });

    [Fact]
    [Trait("Criterio", "U-00/CA-6")]
    public Task ControlesConClasesInstitucionales_SeRenderizanSinErroresEnVentana() =>
        SesionAvalonia.Ejecutar(() =>
        {
            var titulo = new TextBlock { Text = "Módulo institucional" };
            titulo.Classes.Add("titulo-pagina");

            var botonAccent = new Button { Content = "Guardar" };
            botonAccent.Classes.Add("accent");

            var botonPrimario = new Button { Content = "Confirmar" };
            botonPrimario.Classes.Add("boton-primario");

            var botonPeligro = new Button { Content = "Revocar" };
            botonPeligro.Classes.Add("boton-peligro");

            var entrada = new TextBox { PlaceholderText = "Identificación" };
            var selector = new ComboBox { ItemsSource = OpcionesIdentificacion, SelectedIndex = 0 };

            var pestanas = new TabControl
            {
                ItemsSource = new[]
                {
                    new TabItem { Header = "General", Content = new TextBlock { Text = "Detalle" } },
                    new TabItem { Header = "Historial", Content = new TextBlock { Text = "Bitácora" } },
                },
            };

            var textoInsignia = new TextBlock { Text = "Activa" };
            textoInsignia.Classes.Add("insignia-texto");

            var insignia = new Border { Child = textoInsignia };
            insignia.Classes.Add("insignia");
            insignia.Classes.Add("insignia-activa");

            var textoBanner = new TextBlock { Text = "Verifique los datos antes de confirmar." };
            textoBanner.Classes.Add("banner-advertencia-texto");

            var banner = new Border { Child = textoBanner };
            banner.Classes.Add("banner-advertencia");

            var contenidoTarjeta = new StackPanel { Spacing = 12 };
            contenidoTarjeta.Children.Add(titulo);
            contenidoTarjeta.Children.Add(entrada);
            contenidoTarjeta.Children.Add(selector);
            contenidoTarjeta.Children.Add(insignia);
            contenidoTarjeta.Children.Add(banner);
            contenidoTarjeta.Children.Add(botonAccent);
            contenidoTarjeta.Children.Add(botonPrimario);
            contenidoTarjeta.Children.Add(botonPeligro);
            contenidoTarjeta.Children.Add(pestanas);

            var tarjeta = new Border { Child = contenidoTarjeta };
            tarjeta.Classes.Add("tarjeta");

            var ventana = new Window
            {
                Width = 800,
                Height = 640,
                Content = new ScrollViewer { Content = tarjeta },
            };

            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                Assert.True(ventana.IsVisible);
                Assert.True(tarjeta.IsVisible);
                Assert.True(botonAccent.IsVisible);
                Assert.True(botonPrimario.IsVisible);
                Assert.True(botonPeligro.IsVisible);
                Assert.True(entrada.IsVisible);
                Assert.True(selector.IsVisible);
                Assert.True(pestanas.IsVisible);
                Assert.True(insignia.IsVisible);
                Assert.True(banner.IsVisible);
                Assert.Equal(Color.Parse("#1B4965"), Assert.IsType<SolidColorBrush>(botonAccent.Background).Color);
                Assert.Equal(Color.Parse("#1B4965"), Assert.IsType<SolidColorBrush>(botonPrimario.Background).Color);
                Assert.Equal(Color.Parse("#B42318"), Assert.IsType<SolidColorBrush>(botonPeligro.Background).Color);
                Assert.Contains(ventana.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "Módulo institucional");
            }
            finally
            {
                ventana.Close();
            }

            return true;
        });

    private static T ObtenerRecurso<T>(Application aplicacion, string clave)
    {
        var encontrado = aplicacion.TryFindResource(clave, ThemeVariant.Light, out var valor);
        Assert.True(encontrado, $"No se encontró el recurso '{clave}' en ThemeVariant.Light.");
        return Assert.IsType<T>(valor);
    }

    private static SolidColorBrush ObtenerPincel(Application aplicacion, string clave) =>
        ObtenerRecurso<SolidColorBrush>(aplicacion, clave);

    private static double RelacionContraste(Color primero, Color segundo)
    {
        var l1 = LuminanciaRelativa(primero);
        var l2 = LuminanciaRelativa(segundo);
        return (Math.Max(l1, l2) + 0.05) / (Math.Min(l1, l2) + 0.05);
    }

    private static double LuminanciaRelativa(Color color)
    {
        static double Canal(byte valor)
        {
            var srgb = valor / 255.0;
            return srgb <= 0.03928 ? srgb / 12.92 : Math.Pow((srgb + 0.055) / 1.055, 2.4);
        }

        return 0.2126 * Canal(color.R) + 0.7152 * Canal(color.G) + 0.0722 * Canal(color.B);
    }
}
