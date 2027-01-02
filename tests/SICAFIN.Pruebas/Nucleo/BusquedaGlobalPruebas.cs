using System.Collections.Concurrent;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;
using Google.Protobuf;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Credito;
using SICAFIN.Contratos.Socios;
using SICAFIN.Escritorio.Controles.Dialogos;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Nucleo;

[Collection("TemaGlobalAvalonia")]
[Trait("Categoria", "Escritorio")]
public sealed class BusquedaGlobalPruebas
{
    [Fact]
    public void AccesosYSinonimosRespetanLasCapacidadesYLosAcentos()
    {
        var reloj = new FakeTimeProvider();
        var sesion = new ConstructorSesionEscritorio().ConCapacidades(
            CatalogoPermisos.RegistrarPersona, CatalogoPermisos.ConcederCredito,
            CatalogoPermisos.AbrirCuentaDeAhorro);
        using var canal = sesion.ConReloj(reloj).ConstruirCanal();
        using var socios = new PantallaSociosViewModel(canal);
        using var creditos = new PantallaListadoCreditoViewModel(canal);
        using var ahorros = new PantallaAperturaAhorroViewModel(canal);
        using var turnos = new PantallaTurnosCajaViewModel(canal);
        using var baja = new PantallaBajaSocioViewModel(canal);
        using var vm = new BusquedaGlobalViewModel(canal, sesion.ConstruirContextoSesion(),
            [socios, creditos, ahorros, turnos, baja], _ => { });

        Assert.True(vm.MostrarGuia);
        Assert.Equal(3, vm.Resultados.Count);
        Assert.DoesNotContain(vm.Resultados, r => ReferenceEquals(r.Pantalla, turnos));
        Assert.DoesNotContain(vm.Resultados, r => ReferenceEquals(r.Pantalla, baja));
        vm.Consulta = "cliente";
        Assert.Contains(vm.Resultados, r => ReferenceEquals(r.Pantalla, socios));
        Assert.DoesNotContain(vm.Resultados, r => ReferenceEquals(r.Pantalla, baja));
        vm.Consulta = "prestamo";
        Assert.Contains(vm.Resultados, r => ReferenceEquals(r.Pantalla, creditos));
        vm.Consulta = "libreta";
        Assert.Contains(vm.Resultados, r => ReferenceEquals(r.Pantalla, ahorros));
        vm.Consulta = "arqueo";
        Assert.Empty(vm.Resultados);
        Assert.False(vm.MostrarGuia);
    }

    [Fact]
    public Task PermisosDeEntidadesCoincidenConPantallasDestino() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            var reloj = new FakeTimeProvider();
            using var transporte = new TransporteBusqueda(false);
            var sesion = new ConstructorSesionEscritorio().ConReloj(reloj).ConServidor(transporte)
                .ConCapacidades(
                    CatalogoPermisos.AdmitirSocio,
                    CatalogoPermisos.CastigarCredito,
                    CatalogoPermisos.DepositarAhorro + ":lectura");
            using var canal = sesion.ConstruirCanal();
            using var vm = new BusquedaGlobalViewModel(canal, sesion.ConstruirContextoSesion(), [], _ => { });
            var terminado = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            void AlCambiar(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
            {
                if (e.PropertyName == nameof(vm.Buscando) && !vm.Buscando)
                {
                    terminado.TrySetResult();
                }
            }
            vm.PropertyChanged += AlCambiar;
            try
            {
                vm.Consulta = "cliente";
                reloj.Advance(TimeSpan.FromMilliseconds(300));
                await terminado.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
                Assert.Empty(transporte.Llamadas);
            }
            finally { vm.PropertyChanged -= AlCambiar; }
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task AgrupaEntidadesYConservaResultadosCuandoUnRpcFalla(bool fallaCredito) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            var reloj = new FakeTimeProvider();
            using var transporte = new TransporteBusqueda(fallaCredito);
            var sesion = new ConstructorSesionEscritorio().ConReloj(reloj).ConServidor(transporte)
                .ConCapacidades(CatalogoPermisos.RegistrarPersona, CatalogoPermisos.ConcederCredito,
                    CatalogoPermisos.AbrirCuentaDeAhorro);
            using var canal = sesion.ConstruirCanal();
            using var socios = new PantallaSociosViewModel(canal);
            using var creditos = new PantallaListadoCreditoViewModel(canal);
            using var ahorros = new PantallaAperturaAhorroViewModel(canal);
            using var vm = new BusquedaGlobalViewModel(canal, sesion.ConstruirContextoSesion(),
                [socios, creditos, ahorros], _ => { });
            var terminado = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            void AlCambiar(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
            {
                if (e.PropertyName == nameof(vm.Buscando) && !vm.Buscando)
                {
                    terminado.TrySetResult();
                }
            }
            vm.PropertyChanged += AlCambiar;
            try
            {
                vm.Consulta = "cliente";
                reloj.Advance(TimeSpan.FromMilliseconds(300));
                await terminado.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
                Assert.Contains(vm.Resultados, r => r.Grupo == "Pantallas y acciones");
                Assert.Contains(vm.Resultados, r => r.Grupo == "Socios");
                Assert.Contains(vm.Resultados, r => r.Grupo == "Cuentas de ahorro");
                Assert.Equal(!fallaCredito, vm.Resultados.Any(r => r.Grupo == "Créditos"));
                Assert.Equal(3, transporte.Llamadas.Count);
            }
            finally { vm.PropertyChanged -= AlCambiar; }
        });

    [Fact]
    public Task TecladoRecorreEjecutaYCierra() => SesionAvalonia.Ejecutar(() =>
    {
        var sesion = new ConstructorSesionEscritorio().ConCapacidades(CatalogoPermisos.RegistrarPersona);
        using var canal = sesion.ConstruirCanal();
        using var socios = new PantallaSociosViewModel(canal);
        ResultadoBusquedaGlobal? elegido = null;
        using var vm = new BusquedaGlobalViewModel(canal, sesion.ConstruirContextoSesion(), [socios], r => elegido = r);
        var vista = new DialogoBusquedaGlobal { DataContext = vm };
        var cerrado = false;
        var capa = new CapaDialogo { ComandoCerrar = new RelayCommand(() => cerrado = true) };
        capa.Children.Add(new SuperficieModal { Child = vista });
        var ventana = new Window { Content = capa, Width = 800, Height = 600 };
        try
        {
            ventana.Show();
            Dispatcher.UIThread.RunJobs();
            var entrada = Assert.IsType<TextBox>(vista.FindControl<TextBox>("EntradaBusqueda"));
            capa.IsVisible = false;
            Dispatcher.UIThread.RunJobs();
            capa.IsVisible = true;
            Dispatcher.UIThread.RunJobs();
            Assert.True(entrada.IsFocused);
            entrada.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });
            Assert.NotNull(elegido);
            elegido = null;
            entrada.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Down });
            var lista = Assert.IsType<ListBox>(vista.FindControl<ListBox>("ListaResultados"));
            Assert.Equal(0, lista.SelectedIndex);
            Assert.True(entrada.IsFocused);
            entrada.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Up });
            Assert.Equal(0, lista.SelectedIndex);
            Assert.True(entrada.IsFocused);

            var encabezado = Assert.IsType<EncabezadoDialogo>(vista.GetVisualDescendants().OfType<EncabezadoDialogo>().FirstOrDefault());
            var botonCerrar = Assert.IsType<Button>(encabezado.FindControl<Button>("BotonCerrar"));
            botonCerrar.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });
            Assert.Null(elegido);

            var punteroEvento = new PointerEventArgs(
                InputElement.PointerReleasedEvent,
                lista,
                new Pointer(1, PointerType.Mouse, true),
                lista,
                new Avalonia.Point(1, 1),
                0,
                new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.LeftButtonReleased),
                KeyModifiers.None);
            lista.RaiseEvent(new TappedEventArgs(InputElement.TappedEvent, punteroEvento));
            Assert.Null(elegido);

            lista.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });
            Assert.NotNull(elegido);
            lista.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape });
            Assert.True(cerrado);
            return true;
        }
        finally { ventana.Close(); }
    });

    [Fact]
    public Task ConsultaAnteriorNoSeEjecutaCuandoCambiaAntesDelDebounce() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            var reloj = new FakeTimeProvider();
            using var transporte = new TransporteBusqueda(false);
            var sesion = new ConstructorSesionEscritorio().ConReloj(reloj).ConServidor(transporte)
                .ConCapacidades(CatalogoPermisos.RegistrarPersona);
            using var canal = sesion.ConstruirCanal();
            using var socios = new PantallaSociosViewModel(canal);
            using var vm = new BusquedaGlobalViewModel(canal, sesion.ConstruirContextoSesion(), [socios], _ => { });
            var terminado = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            void AlCambiar(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
            {
                if (e.PropertyName == nameof(vm.Buscando) && !vm.Buscando)
                {
                    terminado.TrySetResult();
                }
            }
            try
            {
                vm.Consulta = "cl";
                reloj.Advance(TimeSpan.FromMilliseconds(100));
                vm.Consulta = "cliente";
                vm.PropertyChanged += AlCambiar;
                reloj.Advance(TimeSpan.FromMilliseconds(300));
                await terminado.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
                Assert.Single(transporte.Llamadas);
            }
            finally { vm.PropertyChanged -= AlCambiar; }
        });

    private sealed class TransporteBusqueda(bool fallaCredito) : HttpMessageHandler
    {
        public ConcurrentBag<string> Llamadas { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var ruta = request.RequestUri?.AbsolutePath ?? string.Empty;
            Llamadas.Add(ruta);
            IMessage respuesta;
            if (ruta.EndsWith("/ListarPadronSocios", StringComparison.Ordinal))
            {
                var socios = new ListarPadronSociosRespuesta { Exito = true };
                socios.Socios.Add(new PadronSocioResumen { SocioId = Guid.CreateVersion7().ToString(), NombreCompleto = "Ana Cliente", NumeroSocio = "123" });
                respuesta = socios;
            }
            else if (ruta.EndsWith("/ListarCuentasAhorro", StringComparison.Ordinal))
            {
                var cuentas = new ListarCuentasAhorroRespuesta { Exito = true };
                cuentas.Cuentas.Add(new CuentaAhorroPadronResumen { CuentaAhorroId = Guid.CreateVersion7().ToString(), NumeroCuenta = "123", TitularNombre = "Ana Cliente" });
                respuesta = cuentas;
            }
            else if (fallaCredito)
            {
                return Task.FromResult(ContratosGrpcPrueba.Enmarcar(new ListarCreditoYSolicitudesRespuesta(), "7"));
            }
            else
            {
                var creditos = new ListarCreditoYSolicitudesRespuesta { Exito = true };
                creditos.Filas.Add(new FilaCreditoYSolicitud { CreditoId = Guid.CreateVersion7().ToString(), NumeroOperacion = "C-123", NombreSocio = "Ana Cliente" });
                respuesta = creditos;
            }
            return Task.FromResult(ContratosGrpcPrueba.Enmarcar(respuesta));
        }
    }
}
