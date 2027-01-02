using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SICAFIN.Escritorio.Controles;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Socios;

[Trait("Categoria", "Escritorio")]
public sealed class BuscadorSocioPredictivoPruebas
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task LaEntradaYLaLupaUsanLosRecursosDelTema(bool oscuro) =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            var tema = oscuro ? ThemeVariant.Dark : ThemeVariant.Light;
            var buscador = new BuscadorSocioPredictivo();
            var ventana = new Window { Content = buscador, RequestedThemeVariant = tema, Width = 520, Height = 280 };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                var entrada = Assert.Single(buscador.GetVisualDescendants().OfType<TextBox>(), control => control.Name == "PART_TextBox");
                var boton = Assert.IsType<Button>(entrada.InnerLeftContent);
                var lupa = Assert.IsType<PathIcon>(boton.Content);
                var aplicacion = Assert.IsAssignableFrom<Application>(Application.Current);
                Assert.True(aplicacion.TryFindResource("ColorFondoEntrada", tema, out var fondo));
                Assert.True(aplicacion.TryFindResource("ColorTextoSecundario", tema, out var texto));
                Assert.Multiple(
                    () => Assert.Equal(Assert.IsAssignableFrom<ISolidColorBrush>(fondo).Color, Assert.IsAssignableFrom<ISolidColorBrush>(entrada.Background).Color),
                    () => Assert.Equal(Assert.IsAssignableFrom<ISolidColorBrush>(texto).Color, Assert.IsAssignableFrom<ISolidColorBrush>(lupa.Foreground).Color),
                    () => Assert.Equal(200, entrada.MaxLength));
            }
            finally
            {
                ventana.Close();
            }

            return Task.CompletedTask;
        });

    [Theory]
    [InlineData("S-001")]
    [InlineData("1710034065")]
    [InlineData("P1234567")]
    [InlineData("Pérez")]
    public async Task SugiereDesdeElPadronYSeparaSeleccionDeTexto(string texto)
    {
        using var transporte = new SociosEscritorioPruebas.TransporteSocios();
        using var canal = new ConstructorSesionEscritorio().ConServidor(transporte).ConstruirCanal();
        OpcionBusquedaSocio? elegida = null;
        string? consulta = null;
        var buscador = new BuscadorSocioPredictivoViewModel(canal,
            opcion => { elegida = opcion; return Task.CompletedTask; },
            valor => { consulta = valor; return Task.CompletedTask; });

        var sugerencias = await buscador.SugerirAsync(texto, TestContext.Current.CancellationToken);
        Assert.Equal(texto, transporte.UltimaBusquedaPadron);
        var opcion = Assert.Single(sugerencias);
        await buscador.SeleccionarAsync(opcion);
        Assert.Same(opcion, elegida);
        Assert.Null(consulta);

        await buscador.BuscarTextoAsync("  " + texto + "  ");
        Assert.Equal(texto, consulta);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public Task EnterDistingueTextoLibreDeSugerenciaSeleccionada(bool seleccionar, bool clic) =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            using var canal = new ConstructorSesionEscritorio().ConstruirCanal();
            string? texto = null;
            OpcionBusquedaSocio? elegida = null;
            var opcion = new OpcionBusquedaSocio("persona", "socio", "S-001", "C", "0102030418", "Ana Pérez", "ACTIVO");
            var modelo = new BuscadorSocioPredictivoViewModel(canal,
                valor => { elegida = valor; return Task.CompletedTask; },
                valor => { texto = valor; return Task.CompletedTask; });
            var control = new BuscadorSocioPredictivo { Modelo = modelo };
            var ventana = new Window { Content = control, Width = 520, Height = 280 };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                ventana.UpdateLayout();
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                Dispatcher.UIThread.RunJobs();
                var entrada = Assert.IsAssignableFrom<AutoCompleteBox>(control.FindControl<AutoCompleteBox>("Entrada"));
                entrada.AsyncPopulator = null;
                entrada.MinimumPopulateDelay = TimeSpan.Zero;
                entrada.ItemsSource = new[] { opcion };
                entrada.Focus();
                entrada.Text = "Ana";
                entrada.IsDropDownOpen = true;
                Dispatcher.UIThread.RunJobs();

                if (seleccionar)
                {
                    entrada.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Down });
                    Dispatcher.UIThread.RunJobs();
                    Assert.Null(elegida);
                }

                Button? boton = null;
                if (clic)
                {
                    var caja = Assert.Single(entrada.GetVisualDescendants().OfType<TextBox>());
                    boton = Assert.IsType<Button>(caja.InnerLeftContent);
                    ventana.UpdateLayout();
                    AvaloniaHeadlessPlatform.ForceRenderTimerTick(2);
                    Dispatcher.UIThread.RunJobs();
                    Assert.True(entrada.IsDropDownOpen);
                    var punto = boton.TranslatePoint(new Point(boton.Bounds.Width / 2, boton.Bounds.Height / 2), ventana);
                    Assert.NotNull(punto);
                    var impacto = ventana.InputHitTest(punto.Value);
                    Assert.True(impacto is Visual visual && (ReferenceEquals(visual, boton) || visual.GetVisualAncestors().Contains(boton)),
                        $"El clic en la lupa impactó en {impacto} (punto {punto}, tamaño {boton.Bounds}).");
                    ventana.MouseMove(punto.Value);
                    ventana.MouseDown(punto.Value, MouseButton.Left);
                    ventana.MouseUp(punto.Value, MouseButton.Left);
                }
                else
                {
                    entrada.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });
                }
                Dispatcher.UIThread.RunJobs();
                if (seleccionar)
                {
                    Assert.Same(opcion, elegida);
                    Assert.Null(texto);
                }
                else
                {
                    Assert.Equal("Ana", texto);
                    Assert.Null(elegida);
                }

                if (boton is not null)
                {
                    ventana.Content = null;
                    Dispatcher.UIThread.RunJobs();
                    texto = null;
                    elegida = null;
                    boton.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                    Dispatcher.UIThread.RunJobs();
                    Assert.Null(texto);
                    Assert.Null(elegida);
                }
            }
            finally
            {
                ventana.Close();
            }

            return Task.CompletedTask;
        });
}
