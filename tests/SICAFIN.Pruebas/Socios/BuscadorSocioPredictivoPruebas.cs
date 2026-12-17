using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using SICAFIN.Escritorio.Controles;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Socios;

[Trait("Categoria", "Escritorio")]
public sealed class BuscadorSocioPredictivoPruebas
{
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
    [InlineData(false)]
    [InlineData(true)]
    public Task EnterDistingueTextoLibreDeSugerenciaSeleccionada(bool seleccionar) =>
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

                entrada.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });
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
            }
            finally
            {
                ventana.Close();
            }

            return Task.CompletedTask;
        });
}
