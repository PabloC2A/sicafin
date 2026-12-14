using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FluentAvalonia.Styling;
using SICAFIN.Escritorio.Controles.Formularios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Nucleo;

[Collection("TemaGlobalAvalonia")]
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
            Assert.Equal(Color.Parse("#1B4965"), acento);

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
    [InlineData("ColorSobrePrimario", "ColorAccionErrorHover")]
    [InlineData("ColorSobrePrimario", "ColorAccionExito")]
    [InlineData("ColorSobrePrimario", "ColorAccionExitoHover")]
    [InlineData("ColorTextoSobreSecundario", "ColorAdvertencia")]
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

    [Fact]
    [Trait("Criterio", "U-00/CA-6")]
    public Task ControlesNativosFluent_CumplenContrasteWcagAaConAcentoInstitucional() =>
        SesionAvalonia.Ejecutar(() =>
        {
            var aplicacion = Application.Current!;
            var fondoAcento = ObtenerPincel(aplicacion, "AccentFillColorDefaultBrush").Color;
            var textoSobreAcento = ObtenerPincel(aplicacion, "TextOnAccentFillColorPrimaryBrush").Color;
            var textoAcento = ObtenerPincel(aplicacion, "AccentTextFillColorPrimaryBrush").Color;
            var superficie = ObtenerPincel(aplicacion, "ColorSuperficie").Color;
            var superficiePagina = ObtenerPincel(aplicacion, "ColorSuperficiePagina").Color;

            Assert.True(RelacionContraste(textoSobreAcento, fondoAcento) >= 4.5);
            Assert.True(RelacionContraste(textoAcento, superficie) >= 4.5);
            Assert.True(RelacionContraste(textoAcento, superficiePagina) >= 4.5);
            return true;
        });

    [Fact]
    [Trait("Criterio", "U-00/CA-6")]
    public Task DatePickerYCalendarDatePicker_AislanBotonesDePlantillaYConservanAlturaDeFila() =>
        SesionAvalonia.Ejecutar(() =>
        {
            var selectorFecha = new DatePicker();
            var calendario = new CampoFecha();
            var entrada = new TextBox { PlaceholderText = "Nombre" };
            var combo = new ComboBox { ItemsSource = OpcionesIdentificacion, SelectedIndex = 0 };

            var boton = new Button { Content = "Consultar" };
            var fila = new StackPanel { Spacing = 8 };
            fila.Children.Add(entrada);
            fila.Children.Add(combo);
            fila.Children.Add(selectorFecha);
            fila.Children.Add(calendario);
            fila.Children.Add(boton);

            var ventana = new Window { Width = 640, Height = 420, Content = fila };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                Assert.Equal(new Thickness(0), selectorFecha.Padding);
                Assert.True(selectorFecha.Bounds.Height <= 44,
                    $"DatePicker midió {selectorFecha.Bounds.Height} px (> 44 px).");

                var flyoutButton = selectorFecha.GetVisualDescendants().OfType<Button>()
                    .FirstOrDefault(b => b.Name == "PART_FlyoutButton");
                Assert.NotNull(flyoutButton);
                Assert.Equal(new Thickness(0), flyoutButton.Padding);

                var calendarButton = calendario.GetVisualDescendants().OfType<Button>()
                    .FirstOrDefault(b => b.Name == "PART_Button");
                Assert.NotNull(calendarButton);
                Assert.Equal(0d, calendarButton.MinHeight);

                var entradaFecha = Assert.Single(calendario.GetVisualDescendants().OfType<TextBox>(),
                    campo => campo.Name == "PART_TextBox");
                Assert.Equal(entrada.Bounds.Height, selectorFecha.Bounds.Height, 0);
                Assert.Equal(entrada.Bounds.Height, calendario.Bounds.Height, 0);
                Assert.Equal(entrada.Bounds.Height, entradaFecha.Bounds.Height, 0);
                Assert.Equal(Avalonia.Layout.VerticalAlignment.Center, entrada.VerticalContentAlignment);
                Assert.Equal(Avalonia.Layout.VerticalAlignment.Center, entradaFecha.VerticalContentAlignment);
                Assert.InRange(flyoutButton.Bounds.Height, selectorFecha.Bounds.Height - 2d, selectorFecha.Bounds.Height);
                Assert.Equal(Avalonia.Layout.VerticalAlignment.Center, selectorFecha.VerticalContentAlignment);
                Assert.Equal(Avalonia.Layout.VerticalAlignment.Center, calendario.VerticalContentAlignment);
                Assert.Equal(Avalonia.Layout.VerticalAlignment.Center, boton.VerticalContentAlignment);
            }
            finally
            {
                ventana.Close();
            }

            return true;
        });

    [Fact]
    [Trait("Criterio", "U-00/CA-6")]
    public Task TabItemSeleccionado_OcultaIndicadorNativoDuplicado() =>
        SesionAvalonia.Ejecutar(() =>
        {
            var pestana = new TabItem { Header = "General", Content = new TextBlock { Text = "Contenido" } };
            var control = new TabControl
            {
                ItemsSource = new[]
                {
                    pestana,
                    new TabItem { Header = "Bitácora", Content = new TextBlock { Text = "Registro" } },
                },
                SelectedIndex = 0,
            };

            var ventana = new Window { Width = 640, Height = 320, Content = control };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                var pipe = pestana.GetVisualDescendants().OfType<Rectangle>()
                    .FirstOrDefault(r => r.Name == "PART_SelectedPipe");
                Assert.NotNull(pipe);
                Assert.True(!pipe.IsVisible || pipe.Opacity == 0d || pipe.Bounds.Height == 0d,
                    $"PART_SelectedPipe siguió visible (IsVisible={pipe.IsVisible}, Opacity={pipe.Opacity}, Height={pipe.Bounds.Height}).");
            }
            finally
            {
                ventana.Close();
            }

            return true;
        });

    [Fact]
    [Trait("Criterio", "U-00/CA-6")]
    public Task ToggleSwitch_ConservaEtiquetasEnEspanolPorDefectoYPermiteOcultarlasConClase() =>
        SesionAvalonia.Ejecutar(() =>
        {
            var predeterminado = new ToggleSwitch();
            var compacto = new ToggleSwitch();
            compacto.Classes.Add("sin-etiqueta");

            var panel = new StackPanel { Children = { predeterminado, compacto } };
            var ventana = new Window { Width = 360, Height = 240, Content = panel };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                Assert.Equal("Sí", predeterminado.OnContent);
                Assert.Equal("No", predeterminado.OffContent);
                Assert.Null(compacto.OnContent);
                Assert.Null(compacto.OffContent);
            }
            finally
            {
                ventana.Close();
            }

            return true;
        });

    [Fact]
    [Trait("Criterio", "U-00/CA-6")]
    public Task RecursosDeComboBoxYError_ResuelvenPaletaInstitucional() =>
        SesionAvalonia.Ejecutar(() =>
        {
            var aplicacion = Application.Current!;
            Assert.Equal(Color.Parse("#B42318"), ObtenerPincel(aplicacion, "SystemFillColorCriticalBrush").Color);
            Assert.Equal(Color.Parse("#F4F9FC"), ObtenerPincel(aplicacion, "ComboBoxBackgroundPointerOver").Color);
            Assert.Equal(Color.Parse("#1B4965"), ObtenerPincel(aplicacion, "ComboBoxBorderBrushPointerOver").Color);
            return true;
        });

    [Theory]
    [InlineData("ColorTextoPrimario", "ColorSuperficie")]
    [InlineData("ColorTextoPrimario", "ColorSuperficiePagina")]
    [InlineData("ColorTextoSecundario", "ColorSuperficie")]
    [InlineData("ColorTextoSecundario", "ColorSuperficiePagina")]
    [InlineData("ColorTextoAccionPrimaria", "ColorAccionPrimaria")]
    [InlineData("ColorSobrePrimario", "ColorAccionError")]
    [InlineData("ColorSobrePrimario", "ColorAccionErrorHover")]
    [InlineData("ColorSobrePrimario", "ColorAccionExito")]
    [InlineData("ColorSobrePrimario", "ColorAccionExitoHover")]
    [InlineData("ColorTextoSobreSecundario", "ColorAdvertencia")]
    [InlineData("ColorTextoError", "ColorSuperficieError")]
    [InlineData("ColorTextoAdvertencia", "ColorSuperficieAdvertencia")]
    [InlineData("ColorExitoOscuro", "ColorSuperficieExito")]
    [InlineData("ColorInfoOscuro", "ColorSuperficieInfo")]
    [InlineData("ColorPrimario", "ColorSuperficie")]
    [InlineData("ColorSobrePrimario", "ColorSuperficieMarca")]
    [InlineData("ColorSobrePrimarioAtenuado", "ColorSuperficieMarca")]
    [InlineData("ColorTextoSobreSecundario", "ColorAcentoBarraLateral")]
    [Trait("Criterio", "U-00/CA-6")]
    public Task PaletaInstitucionalOscura_CumpleContrasteMinimoWcagAa(string claveTexto, string claveFondo) =>
        SesionAvalonia.Ejecutar(() =>
        {
            var aplicacion = Application.Current!;
            var texto = ObtenerPincel(aplicacion, claveTexto, ThemeVariant.Dark).Color;
            var fondo = ObtenerPincel(aplicacion, claveFondo, ThemeVariant.Dark).Color;

            var contraste = RelacionContraste(texto, fondo);

            Assert.True(contraste >= 4.5,
                $"En tema oscuro el par {claveTexto} ({texto}) sobre {claveFondo} ({fondo}) obtuvo contraste {contraste:F2}:1 (< 4.5:1).");
            return true;
        });

    [Fact]
    [Trait("Criterio", "U-00/CA-6")]
    public Task ControlesNativosFluentOscuros_CumplenContrasteWcagAa() =>
        SesionAvalonia.Ejecutar(() =>
        {
            var aplicacion = Application.Current!;
            var fondoAcento = ObtenerPincel(aplicacion, "AccentFillColorDefaultBrush", ThemeVariant.Dark).Color;
            var textoSobreAcento = ObtenerPincel(aplicacion, "TextOnAccentFillColorPrimaryBrush", ThemeVariant.Dark).Color;
            var textoAcento = ObtenerPincel(aplicacion, "AccentTextFillColorPrimaryBrush", ThemeVariant.Dark).Color;
            var superficie = ObtenerPincel(aplicacion, "ColorSuperficie", ThemeVariant.Dark).Color;
            var superficiePagina = ObtenerPincel(aplicacion, "ColorSuperficiePagina", ThemeVariant.Dark).Color;

            Assert.True(RelacionContraste(textoSobreAcento, fondoAcento) >= 4.5);
            Assert.True(RelacionContraste(textoAcento, superficie) >= 4.5);
            Assert.True(RelacionContraste(textoAcento, superficiePagina) >= 4.5);
            return true;
        });

    [Fact]
    [Trait("Criterio", "U-00/CA-6")]
    public Task PaletaInstitucional_MantieneParidadDeClavesEntreClaroYOscuro() =>
        SesionAvalonia.Ejecutar(() =>
        {
            var aplicacion = Application.Current!;
            string[] clavesPincel =
            [
                "ColorPrimario", "ColorPrimarioHover", "ColorPrimarioPresionado",
                "ColorSecundario", "ColorSecundarioHover", "ColorSecundarioPresionado",
                "ColorSuperficieSecundaria", "ColorSuperficieSeleccion",
                "ColorAccionPrimaria", "ColorTextoAccionPrimaria",
                "ColorAccionError", "ColorAccionErrorHover", "ColorAccionErrorPresionado",
                "ColorAccionExito", "ColorAccionExitoHover", "ColorAccionExitoPresionado",
                "ColorFondo", "ColorSuperficie", "ColorSuperficiePagina", "ColorSuperficieAtenuada",
                "ColorBorde", "ColorBordeFoco", "ColorTextoPrimario", "ColorTextoSecundario",
                "ColorSobrePrimario", "ColorTextoSobreSecundario", "ColorEsqueleto",
                "ColorFondoEntrada", "ColorFondoEntradaHover", "ColorFondoEntradaSoloLectura",
                "ColorExito", "ColorExitoOscuro", "ColorSuperficieExito",
                "ColorAdvertencia", "ColorSuperficieAdvertencia", "ColorTextoAdvertencia",
                "ColorError", "ColorTextoError", "ColorBordeError", "ColorSuperficieError", "ColorSuperficieAlertaError",
                "ColorInfo", "ColorInfoOscuro", "ColorSuperficieInfo",
                "ColorSuperficieMarca", "ColorVeloModal", "ColorVeloClaro",
                "ColorSobrePrimarioAtenuado", "ColorSobrePrimarioFuerte", "ColorSobrePrimarioHover", "ColorSobrePrimarioSeleccionado",
                "ColorFondoBarraLateral", "ColorTextoBarraLateral", "ColorSubtextoBarraLateral",
                "ColorSeparadorBarraLateral", "ColorHoverBarraLateral", "ColorPresionadoBarraLateral", "ColorAcentoBarraLateral",
                "SystemFillColorCriticalBrush", "ComboBoxBackgroundPointerOver", "ComboBoxBorderBrushPointerOver",
                "ComboBoxDropDownBackground", "ComboBoxDropDownBorderBrush",
            ];

            string[] clavesSombra =
            [
                "SombraTarjeta", "SombraEncabezado", "SombraFoco", "SombraFocoPrimario", "SombraFocoEntrada", "SombraErrorEntrada",
            ];

            foreach (var clave in clavesPincel)
            {
                ObtenerPincel(aplicacion, clave, ThemeVariant.Light);
                ObtenerPincel(aplicacion, clave, ThemeVariant.Dark);
            }

            foreach (var clave in clavesSombra)
            {
                ObtenerRecurso<BoxShadows>(aplicacion, clave, ThemeVariant.Light);
                ObtenerRecurso<BoxShadows>(aplicacion, clave, ThemeVariant.Dark);
            }

            return true;
        });

    [Theory]
    [InlineData("ColorBorde", "ColorSuperficie", false)]
    [InlineData("ColorBorde", "ColorFondoEntrada", false)]
    [InlineData("TextControlBorderBrush", "TextControlBackground", false)]
    [InlineData("ComboBoxBorderBrush", "ComboBoxBackground", false)]
    [InlineData("ColorBorde", "ColorSuperficie", true)]
    [InlineData("ColorBorde", "ColorFondoEntrada", true)]
    [InlineData("TextControlBorderBrush", "TextControlBackground", true)]
    [InlineData("ComboBoxBorderBrush", "ComboBoxBackground", true)]
    public Task BordesInteractivos_CumplenContrasteMinimoWcagNoTextual(string claveBorde, string claveFondo, bool oscuro) =>
        SesionAvalonia.Ejecutar(() =>
        {
            var aplicacion = Application.Current!;
            var tema = oscuro ? ThemeVariant.Dark : ThemeVariant.Light;
            var borde = ObtenerPincel(aplicacion, claveBorde, tema).Color;
            var fondo = ObtenerPincel(aplicacion, claveFondo, tema).Color;

            var contraste = RelacionContraste(borde, fondo);

            Assert.True(contraste >= 3.0,
                $"En tema {tema} el borde {claveBorde} ({borde}) sobre {claveFondo} ({fondo}) obtuvo contraste {contraste:F2}:1 (< 3.0:1).");
            return true;
        });

    private static T ObtenerRecurso<T>(Application aplicacion, string clave) =>
        ObtenerRecurso<T>(aplicacion, clave, ThemeVariant.Light);

    private static T ObtenerRecurso<T>(Application aplicacion, string clave, ThemeVariant tema)
    {
        var encontrado = aplicacion.TryFindResource(clave, tema, out var valor);
        Assert.True(encontrado, $"No se encontró el recurso '{clave}' en {tema}.");
        return Assert.IsType<T>(valor);
    }

    private static SolidColorBrush ObtenerPincel(Application aplicacion, string clave) =>
        ObtenerRecurso<SolidColorBrush>(aplicacion, clave, ThemeVariant.Light);

    private static SolidColorBrush ObtenerPincel(Application aplicacion, string clave, ThemeVariant tema) =>
        ObtenerRecurso<SolidColorBrush>(aplicacion, clave, tema);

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
