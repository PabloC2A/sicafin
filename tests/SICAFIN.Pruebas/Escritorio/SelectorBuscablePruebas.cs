using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SICAFIN.Escritorio.Controles.Formularios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Escritorio;

public sealed class SelectorBuscablePruebas
{
    [Fact]
    public Task SoltarEnElFondoNoConfirmaLaFilaResaltada() =>
        SesionAvalonia.Ejecutar(() =>
        {
            var selector = new SelectorBuscable { Opciones = Enumerable.Range(1, 40).Select(i => $"Opción {i}").ToArray() };
            var ventana = new Window { Content = selector, Width = 360, Height = 300 };
            try
            {
                ventana.Show();
                selector.DesplegableAbierto = true;
                Dispatcher.UIThread.RunJobs();
                var lista = Assert.IsType<ListBox>(selector.FindControl<ListBox>("ListaOpciones"));
                lista.SelectedIndex = 0;
                using var puntero = new Pointer(1, PointerType.Mouse, true);
                var propiedades = new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.LeftButtonReleased);
                lista.RaiseEvent(new PointerReleasedEventArgs(lista, puntero, ventana, default, 0, propiedades, KeyModifiers.None, MouseButton.Left));
                Assert.Null(selector.OpcionSeleccionada);
                Assert.True(selector.DesplegableAbierto);

                var fila = Assert.IsType<ListBoxItem>(lista.ContainerFromIndex(0));
                fila.RaiseEvent(new PointerReleasedEventArgs(fila, puntero, ventana, default, 0, propiedades, KeyModifiers.None, MouseButton.Left));
                Assert.Equal("Opción 1", selector.OpcionSeleccionada);
                Assert.False(selector.DesplegableAbierto);
                return true;
            }
            finally
            {
                ventana.Close();
            }
        });

    [Fact]
    public Task CierrePorTecladoYDesmontajeConservanElEnlaceExterno() =>
        SesionAvalonia.Ejecutar(() =>
        {
            var origen = new Button { IsEnabled = false };
            var selector = new SelectorBuscable { Opciones = ["Uno", "Dos"] };
            using var enlace = selector.Bind(SelectorBuscable.DesplegableAbiertoProperty, origen.GetObservable(Button.IsEnabledProperty));
            var ventana = new Window { Content = selector, Width = 360, Height = 300 };
            try
            {
                ventana.Show();
                origen.IsEnabled = true;
                Dispatcher.UIThread.RunJobs();
                Assert.True(selector.DesplegableAbierto);
                var entrada = Assert.IsType<TextBox>(selector.FindControl<TextBox>("Entrada"));
                entrada.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape });
                Assert.False(selector.DesplegableAbierto);

                origen.IsEnabled = false;
                origen.IsEnabled = true;
                Assert.True(selector.DesplegableAbierto);
                ventana.Content = null;
                Assert.False(selector.DesplegableAbierto);

                origen.IsEnabled = false;
                ventana.Content = selector;
                origen.IsEnabled = true;
                Dispatcher.UIThread.RunJobs();
                Assert.True(selector.DesplegableAbierto);
                return true;
            }
            finally
            {
                ventana.Close();
            }
        });

    [Fact]
    public Task LaCargaEnLaMismaColeccionActualizaElFiltroSinAbrirLaListaSinFoco() =>
        SesionAvalonia.Ejecutar(() =>
        {
            var opciones = new ObservableCollection<string> { "Ahorro" };
            var selector = new SelectorBuscable { Opciones = opciones };
            var otro = new Button { Content = "Otro" };
            var ventana = new Window { Content = new StackPanel { Children = { otro, selector } } };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                otro.Focus();
                selector.TextoBusqueda = "Crédito";
                Assert.False(selector.DesplegableAbierto);
                opciones.Add("Crédito social");
                Assert.Equal("Crédito social", Assert.Single(selector.OpcionesFiltradas));

                var nueva = new ObservableCollection<string>();
                selector.Opciones = nueva;
                opciones.Add("Crédito comercial");
                Assert.Empty(selector.OpcionesFiltradas);
                nueva.Add("Crédito productivo");
                Assert.Equal("Crédito productivo", Assert.Single(selector.OpcionesFiltradas));
                return true;
            }
            finally
            {
                ventana.Close();
            }
        });

    [Fact]
    public Task EscapeCierraSoloUnDesplegableAbiertoYTabConservaLaNavegacionDeFoco() =>
        SesionAvalonia.Ejecutar(() =>
        {
            var selector = new SelectorBuscable { Opciones = ["Uno", "Dos"] };
            var anterior = new Button { Content = "Anterior" };
            var siguiente = new Button { Content = "Siguiente" };
            var ventana = new Window
            {
                Content = new StackPanel { Children = { anterior, selector, siguiente } },
                Width = 360,
                Height = 300,
            };

            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                var entrada = Assert.IsType<TextBox>(selector.FindControl<TextBox>("Entrada"));
                entrada.Focus();

                var escapeCerrado = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape };
                entrada.RaiseEvent(escapeCerrado);
                Assert.False(escapeCerrado.Handled);

                selector.DesplegableAbierto = true;
                var escapeAbierto = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape };
                entrada.RaiseEvent(escapeAbierto);
                Assert.True(escapeAbierto.Handled);
                Assert.False(selector.DesplegableAbierto);

                selector.DesplegableAbierto = true;
                var tab = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Tab };
                entrada.RaiseEvent(tab);
                Assert.True(siguiente.IsFocused);
                Assert.False(selector.DesplegableAbierto);

                selector.DesplegableAbierto = true;
                entrada.Focus();
                var shiftTab = new KeyEventArgs
                {
                    RoutedEvent = InputElement.KeyDownEvent,
                    Key = Key.Tab,
                    KeyModifiers = KeyModifiers.Shift,
                };
                entrada.RaiseEvent(shiftTab);
                Assert.True(anterior.IsFocused);
                Assert.False(selector.DesplegableAbierto);
                return true;
            }
            finally
            {
                ventana.Close();
            }
        });

    [Fact]
    public Task FiltraEnVivoYAcotaElDesplegableAlAnchoDelControl() =>
        SesionAvalonia.Ejecutar(() =>
        {
            var selector = new SelectorBuscable
            {
                Opciones = ["Ahorro", "Crédito", "Ahorro programado"],
                MaxDropDownHeight = 180,
                Width = 220,
            };
            var ventana = new Window { Content = selector, Width = 400, Height = 260 };

            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                ventana.UpdateLayout();

                var entrada = Assert.IsType<TextBox>(selector.FindControl<TextBox>("Entrada"));
                var lista = Assert.IsType<ListBox>(selector.FindControl<ListBox>("ListaOpciones"));
                var popup = Assert.IsType<Popup>(selector.FindControl<Popup>("Desplegable"));

                entrada.Text = "ah";
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(["Ahorro", "Ahorro programado"], selector.OpcionesFiltradas);

                entrada.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Down });
                entrada.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Down });
                entrada.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });
                Assert.Equal("Ahorro programado", selector.OpcionSeleccionada);
                Assert.Equal(entrada, TopLevel.GetTopLevel(selector)?.FocusManager?.GetFocusedElement());

                selector.DesplegableAbierto = true;
                Dispatcher.UIThread.RunJobs();
                Assert.True(popup.IsOpen);
                Assert.Equal(selector.Bounds.Width, popup.Width);
                Assert.Equal(180, lista.MaxHeight);

                entrada.Text = "ahorro pro";
                Dispatcher.UIThread.RunJobs();
                Assert.Null(selector.OpcionSeleccionada);
                Assert.Equal(["Ahorro programado"], selector.OpcionesFiltradas);
                return true;
            }
            finally
            {
                ventana.Close();
            }
        });

    [Fact]
    public Task SeleccionProgramaticaDeOpcionNoAbreDesplegableYNullLimpiaTexto() =>
        SesionAvalonia.Ejecutar(() =>
        {
            var selector = new SelectorBuscable
            {
                Opciones = ["Uno", "Dos"],
            };
            var ventana = new Window { Content = selector, Width = 360, Height = 240 };

            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                selector.OpcionSeleccionada = "Uno";
                Dispatcher.UIThread.RunJobs();
                Assert.Equal("Uno", selector.TextoBusqueda);
                Assert.False(selector.DesplegableAbierto);

                selector.OpcionSeleccionada = null;
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(string.Empty, selector.TextoBusqueda);
                Assert.False(selector.DesplegableAbierto);
                return true;
            }
            finally
            {
                ventana.Close();
            }
        });

    [Fact]
    public Task SoportaElementosTipadosYMuestraSinCoincidenciasAlFiltrar() =>
        SesionAvalonia.Ejecutar(() =>
        {
            var ahorro = new OpcionPrueba("A", "Ahorro vista");
            var credito = new OpcionPrueba("B", "Crédito ordinario");
            var selector = new SelectorBuscable
            {
                Elementos = new[] { ahorro, credito },
                PropiedadEtiqueta = nameof(OpcionPrueba.Etiqueta),
                Width = 260,
            };
            var ventana = new Window { Content = selector, Width = 400, Height = 260 };

            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                selector.ElementoSeleccionado = ahorro;
                Dispatcher.UIThread.RunJobs();
                Assert.Equal("Ahorro vista", selector.TextoBusqueda);
                Assert.False(selector.DesplegableAbierto);

                selector.ElementoSeleccionado = null;
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(string.Empty, selector.TextoBusqueda);
                Assert.False(selector.DesplegableAbierto);

                var entrada = Assert.IsType<TextBox>(selector.FindControl<TextBox>("Entrada"));
                var sinCoincidencias = Assert.IsType<TextBlock>(selector.FindControl<TextBlock>("SinCoincidencias"));

                entrada.Text = "créd";
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(["Crédito ordinario"], selector.OpcionesFiltradas);
                Assert.True(selector.HayResultados);
                Assert.False(sinCoincidencias.IsVisible);

                entrada.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Down });
                entrada.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });
                Dispatcher.UIThread.RunJobs();
                Assert.Same(credito, selector.ElementoSeleccionado);
                Assert.Null(selector.OpcionSeleccionada);
                Assert.False(selector.DesplegableAbierto);

                entrada.Text = "zzz";
                Dispatcher.UIThread.RunJobs();
                Assert.Empty(selector.OpcionesFiltradas);
                Assert.False(selector.HayResultados);
                Assert.True(sinCoincidencias.IsVisible);
                Assert.Equal("Sin coincidencias", sinCoincidencias.Text);
                return true;
            }
            finally
            {
                ventana.Close();
            }
        });

    private sealed record OpcionPrueba(string Codigo, string Etiqueta);
}
