using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Contratos.ControlAcceso;
using SICAFIN.Escritorio;
using SICAFIN.Escritorio.Controles.Dialogos;
using SICAFIN.Escritorio.Controles.Formularios;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Nucleo;

[Trait("Categoria", "Escritorio")]
public sealed class InactividadSesionPruebas
{
    [Fact]
    public Task AvisoContinuacionYBloqueoRespetanElReloj() => SesionAvalonia.EjecutarAsync(async () =>
    {
        var reloj = new FakeTimeProvider();
        using var canal = new CanalServicio(new HttpClientHandler(), reloj: reloj);
        using var vm = new MainWindowViewModel(new CatalogoPantallas([]), canal) { EstaAutenticado = true };
        vm.IniciarControlInactividad();
        reloj.Advance(TimeSpan.FromMinutes(13));
        Dispatcher.UIThread.RunJobs();
        Assert.True(vm.MostrarAvisoInactividad);
        vm.ContinuarTrabajandoCommand.Execute(null);
        Assert.False(vm.MostrarAvisoInactividad);
        reloj.Advance(TimeSpan.FromMinutes(14));
        Dispatcher.UIThread.RunJobs();
        Assert.True(vm.MostrarAvisoInactividad);
        Assert.False(vm.SesionBloqueada);
        reloj.Advance(TimeSpan.FromMinutes(1));
        Dispatcher.UIThread.RunJobs();
        Assert.True(vm.SesionBloqueada);
        vm.AbrirBusquedaGlobalCommand.Execute(true);
        vm.AbrirBusquedaAyudaCommand.Execute(true);
        Assert.False(vm.MostrarBusquedaGlobal);
        Assert.False(vm.MostrarAyudaEscritorio);
        await Task.CompletedTask;
    });

    [Fact]
    public Task ClaveIncorrectaSeLimpiaYLaCorrectaDesbloquea() => SesionAvalonia.EjecutarAsync(async () =>
    {
        var reloj = new FakeTimeProvider();
        using var servidor = new ServidorGrpcSimulado().Registrar<DesbloquearSesionSolicitud, DesbloquearSesionRespuesta>(
            "/DesbloquearSesion", solicitud => new DesbloquearSesionRespuesta
            {
                Exito = solicitud.Clave == "correcta",
                NuevoToken = solicitud.Clave == "correcta" ? "token-desbloqueado-sintetico" : string.Empty,
            });
        using var canal = new CanalServicio(servidor, reloj: reloj);
        using var vm = new MainWindowViewModel(new CatalogoPantallas([]), canal) { EstaAutenticado = true };
        vm.IniciarControlInactividad();
        reloj.Advance(TimeSpan.FromMinutes(15));
        Dispatcher.UIThread.RunJobs();
        vm.ClaveDesbloqueo = "incorrecta";
        await vm.DesbloquearSesionCommand.ExecuteAsync(null);
        Assert.Empty(vm.ClaveDesbloqueo);
        Assert.True(vm.SesionBloqueada);
        Assert.NotEmpty(vm.ErrorDesbloqueo);
        vm.ClaveDesbloqueo = "correcta";
        await vm.DesbloquearSesionCommand.ExecuteAsync(null);
        Assert.Empty(vm.ClaveDesbloqueo);
        Assert.False(vm.SesionBloqueada);
        reloj.Advance(TimeSpan.FromMinutes(13));
        Dispatcher.UIThread.RunJobs();
        Assert.True(vm.MostrarAvisoInactividad);
    });

    [Fact]
    public Task SesionVencidaVuelveAlAcceso() => SesionAvalonia.EjecutarAsync(async () =>
    {
        var reloj = new FakeTimeProvider();
        using var servidor = new ServidorGrpcSimulado().Registrar<DesbloquearSesionSolicitud, DesbloquearSesionRespuesta>(
            "/DesbloquearSesion", _ => new DesbloquearSesionRespuesta
            {
                Error = new SICAFIN.Contratos.Comun.Error { Codigo = "E-SEG-SESION-VENCIDA" }
            });
        using var canal = new CanalServicio(servidor, reloj: reloj);
        using var vm = new MainWindowViewModel(new CatalogoPantallas([]), canal) { EstaAutenticado = true };
        vm.IniciarControlInactividad();
        reloj.Advance(TimeSpan.FromMinutes(15));
        Dispatcher.UIThread.RunJobs();
        vm.ClaveDesbloqueo = "prueba";
        await vm.DesbloquearSesionCommand.ExecuteAsync(null);
        Assert.False(vm.EstaAutenticado);
        Assert.False(vm.SesionBloqueada);
        Assert.Empty(vm.ClaveDesbloqueo);
        Assert.True(vm.HayNotificacionAbierta);
    });

    [Fact]
    public Task BloqueoOcultaLaCarcasaYDesactivaAyudaYAtajos() => SesionAvalonia.EjecutarAsync(async () =>
    {
        var reloj = new FakeTimeProvider();
        using var canal = new CanalServicio(new HttpClientHandler(), reloj: reloj);
        using var vm = new MainWindowViewModel(new CatalogoPantallas([]), canal) { EstaAutenticado = true };
        var ventana = new MainWindow { DataContext = vm };
        try
        {
            ventana.Show();
            Dispatcher.UIThread.RunJobs();
            vm.IniciarControlInactividad();
            vm.AbrirBusquedaAyudaCommand.Execute(true);
            vm.MostrarNotificacion(TipoNotificacion.Error, "Dato financiero");
            Assert.True(vm.MostrarAyudaEscritorio);
            Assert.True(vm.HayNotificacionAbierta);

            reloj.Advance(TimeSpan.FromMinutes(15));
            Dispatcher.UIThread.RunJobs();
            var capa = Assert.IsType<CapaBloqueoSesion>(ventana.FindControl<CapaBloqueoSesion>("CapaSesion"));
            var carcasa = Assert.IsType<Grid>(ventana.FindControl<Grid>("CarcasaPrincipal"));
            var campoClave = Assert.IsType<CampoContrasenia>(capa.FindControl<CampoContrasenia>("EntradaClave"));
            var entrada = Assert.IsType<TextBox>(campoClave.FindControl<TextBox>("EntradaContrasenia"));
            Assert.True(capa.IsEffectivelyVisible);
            Assert.False(carcasa.IsEffectivelyEnabled);
            Assert.False(vm.MostrarAyudaEscritorio);
            Assert.False(vm.MostrarBusquedaGlobal);
            Assert.False(vm.HayNotificacionAbierta);
            Assert.Equal(256, campoClave.LongitudMaxima);
            Assert.Equal('•', entrada.PasswordChar);
            var fondo = Assert.IsAssignableFrom<ISolidColorBrush>(capa.Content is Grid fondoGrid ? fondoGrid.Background : null);
            Assert.Equal(byte.MaxValue, fondo.Color.A);
            var atajo = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.K, KeyModifiers = KeyModifiers.Control };
            entrada.RaiseEvent(atajo);
            Assert.True(atajo.Handled);
            Assert.False(vm.MostrarBusquedaGlobal);
            await Task.CompletedTask;
        }
        finally { ventana.Close(); }
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task CierreAutomaticoRespetaEscriturasPendientes(bool pendiente) => SesionAvalonia.EjecutarAsync(async () =>
    {
        var reloj = new FakeTimeProvider();
        using var servidor = new ServidorGrpcSimulado().Registrar<CerrarSesionSolicitud, CerrarSesionRespuesta>(
            "/CerrarSesion", _ => new CerrarSesionRespuesta { Exito = true });
        using var canal = new CanalServicio(servidor, reloj: reloj);
        using var vm = new MainWindowViewModel(new CatalogoPantallas([]), canal) { EstaAutenticado = true };
        var resultado = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        Task? escritura = null;
        try
        {
            if (pendiente)
            {
                escritura = canal.EjecutarComandoEscritura<string>(Guid.CreateVersion7(),
                    (_, _) => resultado.Task, (_, _) => Task.FromResult<string?>(null));
            }

            var cerrado = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            vm.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName == nameof(MainWindowViewModel.EstaAutenticado) && !vm.EstaAutenticado)
                {
                    cerrado.TrySetResult();
                }
            };
            vm.IniciarControlInactividad();
            reloj.Advance(TimeSpan.FromMinutes(15));
            Dispatcher.UIThread.RunJobs();
            Assert.True(vm.SesionBloqueada);
            reloj.Advance(TimeSpan.FromMinutes(15));
            Dispatcher.UIThread.RunJobs();
            if (pendiente)
            {
                Assert.True(vm.EstaAutenticado);
                Assert.True(vm.SesionBloqueada);
                Assert.NotEmpty(vm.AdvertenciaBloqueo);
                await vm.CerrarSesionBloqueadaCommand.ExecuteAsync(null);
                Assert.DoesNotContain(servidor.Llamadas, l => l.Ruta.EndsWith("/CerrarSesion", StringComparison.Ordinal));
            }
            else
            {
                await cerrado.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
                Assert.False(vm.EstaAutenticado);
                Assert.False(vm.SesionBloqueada);
                Assert.Contains(servidor.Llamadas, l => l.Ruta.EndsWith("/CerrarSesion", StringComparison.Ordinal));
            }
        }
        finally
        {
            resultado.TrySetResult("ok");
            if (escritura is not null)
            {
                await escritura;
            }
        }
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task UnaRespuestaAnteriorNoDesbloqueaOtraSesion(bool errorSesion) => SesionAvalonia.EjecutarAsync(async () =>
    {
        var reloj = new FakeTimeProvider();
        using var transporte = new TransporteDemorado();
        using var canal = new CanalServicio(transporte, reloj: reloj);
        using var vm = new MainWindowViewModel(new CatalogoPantallas([]), canal) { EstaAutenticado = true };
        vm.IniciarControlInactividad();
        reloj.Advance(TimeSpan.FromMinutes(15));
        Dispatcher.UIThread.RunJobs();
        vm.ClaveDesbloqueo = "prueba";
        var desbloqueo = vm.DesbloquearSesionCommand.ExecuteAsync(null);
        await transporte.Iniciado.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        vm.ManejarErrorSesion("E-SEG-SESION");
        canal.EstablecerSesion("sesion-nueva-sintetica");
        vm.EstaAutenticado = true;
        vm.IniciarControlInactividad();
        reloj.Advance(TimeSpan.FromMinutes(15));
        Dispatcher.UIThread.RunJobs();
        transporte.Respuesta.TrySetResult(errorSesion
            ? ServidorGrpcSimulado.CrearRespuestaError(Grpc.Core.StatusCode.Unauthenticated)
            : ServidorGrpcSimulado.CrearRespuestaOk(new DesbloquearSesionRespuesta { Exito = true }));
        await desbloqueo;
        Assert.True(vm.SesionBloqueada);
        Assert.Empty(vm.ClaveDesbloqueo);
    });

    [Fact]
    public Task RespuestaDeDesbloqueoSinNuevoTokenNoDesbloqueaLaSesion() => SesionAvalonia.EjecutarAsync(async () =>
    {
        var reloj = new FakeTimeProvider();
        using var servidor = new ServidorGrpcSimulado().Registrar<DesbloquearSesionSolicitud, DesbloquearSesionRespuesta>(
            "/DesbloquearSesion", _ => new DesbloquearSesionRespuesta { Exito = true, NuevoToken = string.Empty });
        using var canal = new CanalServicio(servidor, reloj: reloj);
        canal.EstablecerSesion("token-inicial-sintetico");
        using var vm = new MainWindowViewModel(new CatalogoPantallas([]), canal) { EstaAutenticado = true };
        vm.IniciarControlInactividad();
        reloj.Advance(TimeSpan.FromMinutes(15));
        Dispatcher.UIThread.RunJobs();
        vm.ClaveDesbloqueo = "correcta";
        await vm.DesbloquearSesionCommand.ExecuteAsync(null);
        Assert.True(vm.SesionBloqueada);
        Assert.NotEmpty(vm.ErrorDesbloqueo);
        Assert.Empty(vm.ClaveDesbloqueo);
    });

    [Fact]
    public Task InterceptorIgnoraErrorDeSesionDeUnTokenAnterior() => SesionAvalonia.EjecutarAsync(async () =>
    {
        var reloj = new FakeTimeProvider();
        using var transporte = new TransporteDemorado();
        using var canal = new CanalServicio(transporte, reloj: reloj);
        var expiraciones = 0;
        canal.SesionExpirada += _ => Interlocked.Increment(ref expiraciones);
        canal.EstablecerSesion("sesion-vieja-sintetica");
        var cliente = canal.Cliente<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>();
        var llamada = cliente.CerrarSesionAsync(new CerrarSesionSolicitud(),
            deadline: canal.CalcularPlazoUtc(TimeSpan.FromSeconds(5))).ResponseAsync;
        await transporte.Iniciado.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        canal.EstablecerSesion("sesion-nueva-sintetica");
        transporte.Respuesta.TrySetResult(ServidorGrpcSimulado.CrearRespuestaError(
            Grpc.Core.StatusCode.Unauthenticated, "E-SEG-SESION"));

        await Assert.ThrowsAsync<Grpc.Core.RpcException>(async () => await llamada);
        Assert.Equal(0, Volatile.Read(ref expiraciones));
    });

    [Fact]
    public Task CerrarSesionBloqueadaMientrasDesbloqueaConservaLaClave() => SesionAvalonia.EjecutarAsync(async () =>
    {
        var reloj = new FakeTimeProvider();
        using var transporte = new TransporteDemorado();
        using var canal = new CanalServicio(transporte, reloj: reloj);
        using var vm = new MainWindowViewModel(new CatalogoPantallas([]), canal) { EstaAutenticado = true };
        vm.IniciarControlInactividad();
        reloj.Advance(TimeSpan.FromMinutes(15));
        Dispatcher.UIThread.RunJobs();
        vm.ClaveDesbloqueo = "clave-en-curso";
        var desbloqueo = vm.DesbloquearSesionCommand.ExecuteAsync(null);
        await transporte.Iniciado.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        vm.ClaveDesbloqueo = "nueva-clave";
        Assert.False(vm.CerrarSesionBloqueadaCommand.CanExecute(null));
        await vm.CerrarSesionBloqueadaCommand.ExecuteAsync(null);
        Assert.Equal("nueva-clave", vm.ClaveDesbloqueo);

        transporte.Respuesta.TrySetResult(ServidorGrpcSimulado.CrearRespuestaOk(new DesbloquearSesionRespuesta { Exito = false }));
        await desbloqueo;
    });

    private sealed class TransporteDemorado : HttpMessageHandler
    {
        public TaskCompletionSource Iniciado { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource<HttpResponseMessage> Respuesta { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Iniciado.TrySetResult();
            return Respuesta.Task.WaitAsync(cancellationToken);
        }
    }
}
