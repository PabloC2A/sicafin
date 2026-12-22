using System.Net.Http;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SICAFIN.Escritorio.Controles;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Credito;

[Trait("Categoria", "Escritorio")]
public sealed class BuscadorCreditoPredictivoPruebas
{
    [Fact]
    public async Task SeleccionTextoLibreEdicionYLimpiarSeparanSusCallbacks()
    {
        using var canal = new ConstructorSesionEscritorio().ConstruirCanal();
        OpcionBusquedaCredito? elegida = null;
        string? busqueda = null;
        var invalidaciones = 0;
        using var modelo = new BuscadorCreditoPredictivoViewModel(
            canal,
            opcion => { elegida = opcion; return Task.CompletedTask; },
            texto => { busqueda = texto; return Task.CompletedTask; },
            alInvalidarSeleccion: () => invalidaciones++);
        var opcion = new OpcionBusquedaCredito("uuid-no-visible", "CRE-001", "Ana Pérez", "***4065",
            "Vigente", "$ 5,000.00", "CRE-001 · Ana Pérez · $ 5,000.00");

        await modelo.SeleccionarAsync(opcion);
        await modelo.BuscarTextoAsync("  Ana  ");
        modelo.EstablecerTexto("CRE-001");
        modelo.NotificarEdicionTexto("CRE-001");
        Assert.Equal("CRE-001", modelo.Texto);
        Assert.Same(opcion, elegida);
        Assert.Equal("Ana", busqueda);
        Assert.Equal(0, invalidaciones);

        modelo.NotificarEdicionTexto("CRE-001x");
        Assert.Equal(1, invalidaciones);
        modelo.Limpiar();
        Assert.Empty(modelo.Texto);
        Assert.Equal(2, invalidaciones);
    }

    [Fact]
    public Task DesconectarControlCancelaYPermiteReadjuntar() =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            using var canal = new ConstructorSesionEscritorio().ConstruirCanal();
            var busqueda = false;
            using var modelo = new BuscadorCreditoPredictivoViewModel(canal, _ => Task.CompletedTask,
                _ => { busqueda = true; return Task.CompletedTask; });
            modelo.EstablecerTexto("CRE-001");
            var control = new BuscadorCreditoPredictivo { Modelo = modelo };
            var ventana = new Window { Content = control, Width = 520, Height = 180 };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                var entrada = Assert.Single(control.GetVisualDescendants().OfType<TextBox>(), caja => caja.Name == "PART_TextBox");
                Assert.IsType<Button>(entrada.InnerLeftContent);
                ventana.Content = null;
                Dispatcher.UIThread.RunJobs();
                ventana.Content = control;
                Dispatcher.UIThread.RunJobs();
                Assert.Contains(control.GetVisualDescendants().OfType<TextBox>(), caja => caja.Name == "PART_TextBox");
                var lupa = Assert.IsType<Button>(entrada.InnerLeftContent);
                lupa.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                Assert.True(busqueda);
            }
            finally
            {
                ventana.Close();
            }
            return Task.CompletedTask;
        });

    [Fact]
    public Task RetirarControlCancelaLaConsultaGrpcEnCurso() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            var ct = TestContext.Current.CancellationToken;
            using var transporte = new TransporteConsultaRetenida();
            using var canal = new ConstructorSesionEscritorio().ConServidor(transporte).ConstruirCanal();
            using var modelo = new BuscadorCreditoPredictivoViewModel(canal, _ => Task.CompletedTask);
            var control = new BuscadorCreditoPredictivo { Modelo = modelo };
            var ventana = new Window { Content = control, Width = 520, Height = 180 };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                var entrada = Assert.Single(control.GetVisualDescendants().OfType<AutoCompleteBox>());
                entrada.Text = "CRE-001";
                var consulta = entrada.AsyncPopulator!("CRE-001", ct);
                await transporte.Iniciada.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
                ventana.Content = null;
                Dispatcher.UIThread.RunJobs();
                await transporte.Cancelada.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
                Assert.Empty(await consulta.WaitAsync(TimeSpan.FromSeconds(5), ct));
            }
            finally
            {
                ventana.Close();
            }
        });

    private sealed class TransporteConsultaRetenida : HttpMessageHandler
    {
        private readonly TaskCompletionSource<HttpResponseMessage> _respuesta = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource Iniciada { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Cancelada { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Iniciada.TrySetResult();
            using var registro = cancellationToken.Register(() => Cancelada.TrySetResult());
            return await _respuesta.Task.WaitAsync(cancellationToken);
        }
    }

    [Fact]
    public Task EnterConfirmaTextoLibreCuandoNoHaySugerenciaResaltada() =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            using var canal = new ConstructorSesionEscritorio().ConstruirCanal();
            string? consulta = null;
            using var modelo = new BuscadorCreditoPredictivoViewModel(canal, _ => Task.CompletedTask,
                texto => { consulta = texto; return Task.CompletedTask; });
            var control = new BuscadorCreditoPredictivo { Modelo = modelo };
            var ventana = new Window { Content = control, Width = 520, Height = 180 };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                var entrada = control.GetVisualDescendants().OfType<AutoCompleteBox>().Single();
                entrada.Text = " CRE-001 ";
                entrada.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });
                Dispatcher.UIThread.RunJobs();
                Assert.Equal("CRE-001", consulta);
            }
            finally
            {
                ventana.Close();
            }
            return Task.CompletedTask;
        });

    [Fact]
    public Task EnterConfirmaLaSugerenciaResaltadaSinBuscarTextoLibre() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var canal = new ConstructorSesionEscritorio().ConstruirCanal();
            OpcionBusquedaCredito? elegida = null;
            string? consulta = null;
            using var modelo = new BuscadorCreditoPredictivoViewModel(canal,
                opcion => { elegida = opcion; return Task.CompletedTask; },
                texto => { consulta = texto; return Task.CompletedTask; });
            var opcion = new OpcionBusquedaCredito("id-interno", "CRE-001", "Ana Pérez", "***4065",
                "Vigente", "$ 5,000.00", "CRE-001 · Ana Pérez · $ 5,000.00");
            var control = new BuscadorCreditoPredictivo { Modelo = modelo };
            var ventana = new Window { Content = control, Width = 520, Height = 180 };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                var entrada = control.GetVisualDescendants().OfType<AutoCompleteBox>().Single();
                entrada.AsyncPopulator = null;
                entrada.MinimumPopulateDelay = TimeSpan.Zero;
                entrada.Focus();
                entrada.Text = "CRE";
                Dispatcher.UIThread.RunJobs();
                entrada.ItemsSource = new[] { opcion };
                entrada.IsDropDownOpen = true;
                Dispatcher.UIThread.RunJobs();
                entrada.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Down });
                Dispatcher.UIThread.RunJobs();
                entrada.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });
                Dispatcher.UIThread.RunJobs();
                await Task.Yield();
                Assert.Same(opcion, elegida);
                Assert.Null(consulta);
            }
            finally
            {
                ventana.Close();
            }
        });
}
