using System.IO;
using System;
using Avalonia.Controls;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Desktop.Bootstrap;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.Shell;
using SICAFIN.Desktop.ViewModels.Seguridad;
using SICAFIN.Desktop.Views.Seguridad;
using SICAFIN.Desktop;
using Xunit;

using SICAFIN.Tests.Soporte;

namespace SICAFIN.Tests.Desktop;

/// <summary>
/// Fase 8 — Application Lifecycle: Composition Root, scopes de sesión,
/// navegación, dispose y contrato de ownership de BootstrapResult.
/// </summary>
[Collection("BootstrapLifecycle")]
public sealed class ApplicationLifecycleTests
{
    [Fact]
    public void T1_CompositionRootUnico_AppNoConstruyeContenedorNiSiembraBD()
    {
        Assert.Null(App.Servicios);

        string dirLogs = CrearDirLogs();
        try
        {
            using BootstrapResult bootstrap = Bootstrapper.Iniciar(
                ["--environment", "Development"],
                dirLogs,
                rutaDbOverride: Path.Combine(dirLogs, "f8-t1.db"));

            Assert.True(bootstrap.DatabaseReady);
            Assert.True(bootstrap.IdentityReady);
            Assert.NotNull(bootstrap.Services);

            // App sigue sin publicar el root hasta que Main inicia el lifetime
            Assert.Null(App.Servicios);

            // Un único root: el de BootstrapResult
            Assert.IsAssignableFrom<ServiceProvider>(bootstrap.Services);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            EliminarDirTemporal(dirLogs);
        }
    }

    [Fact]
    public void T2_LifetimeSeam_AsignaPuenteDuranteEjecucionYLoLimpiaEnFinally()
    {
        string dirLogs = CrearDirLogs();
        string dbPath = Path.Combine(dirLogs, "f8-t2.db");
        try
        {
            Assert.Null(App.Servicios);

            BootstrapResult? capturado = null;
            int exitCode = Program.EjecutarArranque(
                ["--environment", "Development", "--Database:Path", dbPath],
                b => capturado = b,
                dirLogs,
                iniciarAvaliaLifetime: (services, _) =>
                {
                    Assert.NotNull(App.Servicios);
                    Assert.Same(services, App.Servicios);
                    return 7;
                });

            Assert.Equal(7, exitCode);
            Assert.NotNull(capturado);
            Assert.True(capturado.Disposed);
            Assert.Null(App.Servicios);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            EliminarDirTemporal(dirLogs);
        }
    }

    [Fact]
    public void T2b_LifetimeAusente_TestHook_RetornaCeroSinPublicarPuente()
    {
        string dirLogs = CrearDirLogs();
        string dbPath = Path.Combine(dirLogs, "f8-t2b.db");
        try
        {
            BootstrapResult? capturado = null;
            int exitCode = Program.EjecutarArranque(
                ["--environment", "Development", "--Database:Path", dbPath],
                b => capturado = b,
                dirLogs);

            Assert.Equal(0, exitCode);
            Assert.NotNull(capturado);
            Assert.True(capturado.Disposed);
            Assert.Null(App.Servicios);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            EliminarDirTemporal(dirLogs);
        }
    }

    [Fact]
    public void T3_RootNavigator_ShowLogin_DisposeIdempotenteYTrasDisposeLanza()
    {
        string dirLogs = CrearDirLogs();
        try
        {
            using BootstrapResult bootstrap = Bootstrapper.Iniciar(
                ["--environment", "Development"],
                dirLogs,
                rutaDbOverride: Path.Combine(dirLogs, "f8-t3.db"));

            HeadlessAvalonia.Ejecutar(() =>
            {
                var window = new Window();
                var navigator = new RootNavigator(window, bootstrap.Services);

                navigator.ShowLogin();
                Assert.IsType<LoginView>(window.Content);

                navigator.Dispose();
                navigator.Dispose(); // idempotente

                Assert.Throws<ObjectDisposedException>(() => navigator.ShowLogin());
            });
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            EliminarDirTemporal(dirLogs);
        }
    }

    [Fact]
    public void T4_NavigationStore_Clear_LimpiaVMModalYNotificacion()
    {
        string dirLogs = CrearDirLogs();
        try
        {
            using BootstrapResult bootstrap = Bootstrapper.Iniciar(
                ["--environment", "Development"],
                dirLogs,
                rutaDbOverride: Path.Combine(dirLogs, "f8-t4.db"));

            using IServiceScope scope = bootstrap.Services.CreateScope();
            var store = scope.ServiceProvider.GetRequiredService<NavigationStore>();

            store.SetCurrentViewModel(new SimpleModuleStub());
            store.ShowModal(new SimpleModuleStub());
            store.MostrarError("fallo de prueba");

            Assert.NotNull(store.CurrentViewModel);
            Assert.True(store.IsModalOpen);
            Assert.True(store.HayNotificacionAbierta);

            store.Clear();

            Assert.Null(store.CurrentViewModel);
            Assert.False(store.IsModalOpen);
            Assert.False(store.HayNotificacionAbierta);
            Assert.Equal(string.Empty, store.MensajeNotificacion);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            EliminarDirTemporal(dirLogs);
        }
    }

    [Fact]
    public void T5_MainShell_Dispose_DesuscribeNavegacionDeSesion()
    {
        string dirLogs = CrearDirLogs();
        try
        {
            using BootstrapResult bootstrap = Bootstrapper.Iniciar(
                ["--environment", "Development"],
                dirLogs,
                rutaDbOverride: Path.Combine(dirLogs, "f8-t5.db"));

            using IServiceScope scope = bootstrap.Services.CreateScope();
            var sp = scope.ServiceProvider;
            var sesion = sp.GetRequiredService<SesionActual>();
            sesion.Iniciar(NuevaSesion());

            var store = sp.GetRequiredService<NavigationStore>();
            var shell = sp.GetRequiredService<MainShellViewModel>();

            shell.Dispose();
            shell.Dispose(); // idempotente

            // Tras dispose, SolicitarNavegacion ya no resuelve rutas del Shell
            store.SetCurrentViewModel(null);
            store.SolicitarNavegacion("Socios");
            Assert.Null(store.CurrentViewModel);

            sesion.Cerrar();
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            EliminarDirTemporal(dirLogs);
        }
    }

    [Fact]
    public void T6_LoginViewModel_DiPrimario_IniciaSesionSinAppServicios()
    {
        Assert.Null(App.Servicios);

        var sender = Substitute.For<IMediator>();
        var sesion = new SesionActual();

        var vm = new LoginViewModel(sender, sesion);

        Assert.False(sesion.Autenticado);
        Assert.Empty(vm.CodigoCajero); // sin usuario precargado (no se sugieren credenciales)
        Assert.Null(App.Servicios);
    }

    [Fact]
    public void T7_Scopes_NavigationStoreYMainShell_SonScopedPorSesion()
    {
        string dirLogs = CrearDirLogs();
        try
        {
            using BootstrapResult bootstrap = Bootstrapper.Iniciar(
                ["--environment", "Development"],
                dirLogs,
                rutaDbOverride: Path.Combine(dirLogs, "f8-t7.db"));

            using IServiceScope scope1 = bootstrap.Services.CreateScope();
            using IServiceScope scope2 = bootstrap.Services.CreateScope();

            var n1 = scope1.ServiceProvider.GetRequiredService<NavigationStore>();
            var n1b = scope1.ServiceProvider.GetRequiredService<NavigationStore>();
            var n2 = scope2.ServiceProvider.GetRequiredService<NavigationStore>();

            Assert.Same(n1, n1b);
            Assert.NotSame(n1, n2);

            var sesion1 = scope1.ServiceProvider.GetRequiredService<SesionActual>();
            sesion1.Iniciar(NuevaSesion());
            var shell1 = scope1.ServiceProvider.GetRequiredService<MainShellViewModel>();
            Assert.NotNull(shell1);

            // Singleton de sesión: misma instancia en ambos scopes
            var sesion2 = scope2.ServiceProvider.GetRequiredService<SesionActual>();
            Assert.Same(sesion1, sesion2);

            sesion1.Cerrar();
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            EliminarDirTemporal(dirLogs);
        }
    }

    [Fact]
    public void T8_BootstrapResult_EjecutarArranque_LiberaEnOrdenYNoPublicaPuenteSinLifetime()
    {
        string dirLogs = CrearDirLogs();
        string dbPath = Path.Combine(dirLogs, "f8-t8.db");
        try
        {
            BootstrapResult? capturado = null;
            bool desposeadoEnHook = true;

            int exitCode = Program.EjecutarArranque(
                ["--environment", "Development", "--Database:Path", dbPath],
                b =>
                {
                    capturado = b;
                    desposeadoEnHook = b.Disposed;
                },
                dirLogs);

            Assert.Equal(0, exitCode);
            Assert.NotNull(capturado);
            Assert.False(desposeadoEnHook); // aún vivo dentro del hook
            Assert.True(capturado.Disposed); // finally del Program es el único dueño
            Assert.Null(App.Servicios);
            Assert.True(capturado.DatabaseReady);
            Assert.True(capturado.IdentityReady);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            EliminarDirTemporal(dirLogs);
        }
    }

    [Fact]
    public void T9_IViewModelFactory_ResuelveDesdeElScopeActivo()
    {
        string dirLogs = CrearDirLogs();
        try
        {
            using BootstrapResult bootstrap = Bootstrapper.Iniciar(
                ["--environment", "Development"],
                dirLogs,
                rutaDbOverride: Path.Combine(dirLogs, "f8-t9.db"));

            using IServiceScope scope = bootstrap.Services.CreateScope();
            var factory = scope.ServiceProvider.GetRequiredService<IViewModelFactory>();
            Assert.NotNull(factory);

            var login = factory.Crear<LoginViewModel>();
            Assert.NotNull(login);
            Assert.Null(App.Servicios);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            EliminarDirTemporal(dirLogs);
        }
    }

    private static string CrearDirLogs()
    {
        string path = Path.Combine(CarpetasPrueba.Raiz, "SICAFIN_F8_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    private static void EliminarDirTemporal(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, true);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private static SesionDto NuevaSesion() => new(
        Guid.NewGuid(),
        "admin",
        "Administrador del sistema",
        Guid.NewGuid(),
        "Administrador",
        Array.Empty<string>(),
        DateTime.UtcNow);

    private sealed class SimpleModuleStub : SICAFIN.Desktop.Presentation.Validation.ObservableViewModel
    {
    }
}
