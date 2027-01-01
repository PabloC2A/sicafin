using System.Net.Http;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Grpc.Core;
using SICAFIN.Escritorio;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Nucleo;

[Trait("Categoria", "Integracion")]
[Trait("Historia", "U-01")]
[Trait("Categoria", "Escritorio")]
public sealed class NavegacionPruebas
{
    [Fact]
    [Trait("Criterio", "U-01/CA-12")]
    public async Task CatalogoPantallas_DescubrePantallasYMainWindowMuestraLaSeleccionada()
    {
        using var canal = new CanalServicio(new SocketsHttpHandler());
        var catalogoDescubierto = new CatalogoPantallas(canal, static canal => new ComposicionPruebas.PantallaPruebaComposicion(canal));
        var pantalla = catalogoDescubierto.Pantallas.OfType<ComposicionPruebas.PantallaPruebaComposicion>().Single();
        var catalogo = new CatalogoPantallas([pantalla]);
        using var modelo = new MainWindowViewModel(catalogo, canal);

        modelo.AbrirPantallaCommand.Execute(pantalla);
        Assert.Same(pantalla, modelo.PantallaActiva);

        var contenido = await SesionAvalonia.Ejecutar(() =>
        {
            var ventana = new MainWindow { DataContext = modelo };
            ventana.Show();
            var control = Assert.IsType<ContentControl>(ventana.FindControl<ContentControl>("ContenidoPantalla"));
            var activa = control.Content;
            ventana.Close();
            return activa;
        });

        Assert.Same(pantalla, contenido);
    }

    [Fact]
    public void AbrirPantalla_SinAutenticacion_NoPermiteSaltarInicioDeSesion()
    {
        using var composicion = new Composicion(
            new SocketsHttpHandler(),
            fabricasAdicionales: [static canal => new ComposicionPruebas.PantallaPruebaComposicion(canal)]);
        var pantallaOperativa = composicion.Catalogo.Pantallas
            .OfType<ComposicionPruebas.PantallaPruebaComposicion>()
            .Single();
        var pantallaInicial = composicion.ModeloPrincipal.PantallaActiva;

        composicion.ModeloPrincipal.AbrirPantallaCommand.Execute(pantallaOperativa);

        Assert.False(composicion.ModeloPrincipal.EstaAutenticado);
        Assert.Same(pantallaInicial, composicion.ModeloPrincipal.PantallaActiva);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-12")]
    public void CatalogoPantallas_InyectaCanalServicioEnPantallasConConstructor()
    {
        using var canal = new CanalServicio(new SocketsHttpHandler());
        var catalogo = new CatalogoPantallas(canal, static canal => new ComposicionPruebas.PantallaPruebaComposicion(canal));
        var pantalla = catalogo.Pantallas.OfType<ComposicionPruebas.PantallaPruebaComposicion>().Single();

        Assert.Same(canal, pantalla.Canal);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-13")]
    public async Task CanalServicio_ObtenerEstadoActual_DevuelveInstantaneaCoherente()
    {
        var ct = TestContext.Current.CancellationToken;
        using var canal = new CanalServicio(
            new SocketsHttpHandler(),
            new OpcionesCanalServicio { MaximoIntentosEscritura = 1 },
            calculadorEspera: _ => TimeSpan.Zero);

        var inicial = canal.ObtenerEstadoActual();
        Assert.Null(inicial.MensajeEstado);
        Assert.True(inicial.PuedeIniciarNuevaCaptura);

        var comandoId = Guid.CreateVersion7();
        var incierto = await canal.EjecutarComandoEscritura<string>(
            comandoId,
            (_, _) => throw new RpcException(new Status(StatusCode.DeadlineExceeded, "Agotado")),
            (_, _) => Task.FromResult<string?>(null),
            ct);
        Assert.Equal(EstadoComandoEscritura.VerificacionPendiente, incierto.Estado);

        var pendiente = canal.ObtenerEstadoActual();
        Assert.Equal("Verificación pendiente", pendiente.MensajeEstado);
        Assert.False(pendiente.PuedeIniciarNuevaCaptura);

        var resuelto = await canal.VerificarComandoPendiente((_, _) => Task.FromResult<string?>("OK"), ct);
        Assert.Equal(EstadoComandoEscritura.Confirmado, resuelto.Estado);

        var final = canal.ObtenerEstadoActual();
        Assert.Null(final.MensajeEstado);
        Assert.True(final.PuedeIniciarNuevaCaptura);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-12")]
    public async Task MainWindowViewModel_EstadoCambiadoDesdeHiloDeFondo_ActualizaEnHiloUiYDisposeDesuscribe()
    {
        var ct = TestContext.Current.CancellationToken;
        using var canal = new CanalServicio(
            new SocketsHttpHandler(),
            new OpcionesCanalServicio { MaximoIntentosEscritura = 1 },
            calculadorEspera: _ => TimeSpan.Zero);
        var catalogo = new CatalogoPantallas(canal, static canal => new ComposicionPruebas.PantallaPruebaComposicion(canal));

        await SesionAvalonia.EjecutarAsync(async () =>
        {
            var hiloUi = Environment.CurrentManagedThreadId;
            var modelo = new MainWindowViewModel(catalogo, canal);
            try
            {
                Assert.Null(modelo.MensajeEstado);
                Assert.True(modelo.CapturaHabilitada);

                var actualizadoPendienteEnUi = false;
                var actualizadoResueltoEnUi = false;
                var hiloActualizacionPendiente = -1;
                var hiloActualizacionResuelto = -1;
                modelo.PropertyChanged += (_, e) =>
                {
                    if (e.PropertyName == nameof(MainWindowViewModel.CapturaHabilitada))
                    {
                        if (!modelo.CapturaHabilitada && modelo.MensajeEstado == "Verificación pendiente")
                        {
                            actualizadoPendienteEnUi = Dispatcher.UIThread.CheckAccess();
                            hiloActualizacionPendiente = Environment.CurrentManagedThreadId;
                        }
                        else if (modelo.CapturaHabilitada && modelo.MensajeEstado is null)
                        {
                            actualizadoResueltoEnUi = Dispatcher.UIThread.CheckAccess();
                            hiloActualizacionResuelto = Environment.CurrentManagedThreadId;
                        }
                    }
                };

                // Disparar EstadoCambiado desde un hilo de fondo (Task.Run) manteniendo el hilo UI de la sesión.
                var comandoId = Guid.CreateVersion7();
                var tareaPendiente = Task.Run(
                    async () =>
                    {
                        var hiloFondo = Environment.CurrentManagedThreadId;
                        _ = await canal.EjecutarComandoEscritura<string>(
                            comandoId,
                            (_, _) => throw new RpcException(new Status(StatusCode.DeadlineExceeded, "Agotado")),
                            (_, _) => Task.FromResult<string?>(null),
                            ct);
                        return hiloFondo;
                    },
                    ct);

                var hiloFondoPendiente = await tareaPendiente;
                Dispatcher.UIThread.RunJobs();
                var estadoTrasPendiente = (modelo.MensajeEstado, modelo.CapturaHabilitada);

                var tareaResuelto = Task.Run(
                    async () =>
                    {
                        var hiloFondo = Environment.CurrentManagedThreadId;
                        _ = await canal.VerificarComandoPendiente((_, _) => Task.FromResult<string?>("OK"), ct);
                        return hiloFondo;
                    },
                    ct);

                var hiloFondoResuelto = await tareaResuelto;
                Dispatcher.UIThread.RunJobs();
                var estadoTrasResolver = (modelo.MensajeEstado, modelo.CapturaHabilitada);

                // Dispose debe desuscribir EstadoCambiado y no reflejar cambios posteriores.
                modelo.Dispose();
                var comandoPosterior = Guid.CreateVersion7();
                await Task.Run(
                    () => canal.EjecutarComandoEscritura<string>(
                        comandoPosterior,
                        (_, _) => throw new RpcException(new Status(StatusCode.DeadlineExceeded, "Agotado")),
                        (_, _) => Task.FromResult<string?>(null),
                        ct),
                    ct);

                Dispatcher.UIThread.RunJobs();
                var estadoTrasDispose = (modelo.MensajeEstado, modelo.CapturaHabilitada);

                Assert.NotEqual(hiloUi, hiloFondoPendiente);
                Assert.True(actualizadoPendienteEnUi);
                Assert.Equal(hiloUi, hiloActualizacionPendiente);
                Assert.Equal(("Verificación pendiente", false), estadoTrasPendiente);

                Assert.NotEqual(hiloUi, hiloFondoResuelto);
                Assert.True(actualizadoResueltoEnUi);
                Assert.Equal(hiloUi, hiloActualizacionResuelto);
                Assert.Equal((null, true), estadoTrasResolver);

                Assert.Equal((null, true), estadoTrasDispose);
            }
            finally
            {
                modelo.Dispose();
                Dispatcher.UIThread.RunJobs();
            }
        });
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-12")]
    public void Composicion_Dispose_LiberaModeloPrincipalYDesuscribeEstadoCambiado()
    {
        using var composicion = new Composicion(
            new SocketsHttpHandler(),
            new OpcionesCanalServicio { MaximoIntentosEscritura = 1 },
            fabricasAdicionales: static canal => new ComposicionPruebas.PantallaPruebaComposicion(canal));

        var campoEvento = typeof(CanalServicio).GetField(
            nameof(CanalServicio.EstadoCambiado),
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        Assert.NotNull(campoEvento);

        var suscriptoresAntes = ((Delegate?)campoEvento.GetValue(composicion.Canal))?.GetInvocationList();
        Assert.NotNull(suscriptoresAntes);
        Assert.Contains(suscriptoresAntes, d => ReferenceEquals(d.Target, composicion.ModeloPrincipal));

        composicion.Dispose();

        var suscriptoresDespues = ((Delegate?)campoEvento.GetValue(composicion.Canal))?.GetInvocationList();
        Assert.Null(suscriptoresDespues);

        // Segunda llamada debe ser idempotente sin lanzar ObjectDisposedException ni errores de desuscripción.
        composicion.Dispose();
    }
}
