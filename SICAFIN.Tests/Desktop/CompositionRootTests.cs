using System;
using MediatR;
using NSubstitute;
using SICAFIN.Application.Ahorros.Consultas;
using SICAFIN.Application.Ahorros.Dtos;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Navigation.ViewModels;
using SICAFIN.Desktop.Shell;
using SICAFIN.Desktop.ViewModels.Captaciones.Ahorros;
using SICAFIN.Desktop.Views.Captaciones.Ahorros;
using SICAFIN.Domain.Common;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Primitives;
using Serilog.Events;
using SICAFIN.Desktop;
using SICAFIN.Desktop.Bootstrap;
using SICAFIN.Desktop.Services;
using Xunit;

using SICAFIN.Tests.Soporte;

namespace SICAFIN.Tests.Desktop;

public sealed class CompositionRootTests
{
    private static readonly string[] OrdenEsperadoLiberacion = ["Services", "Logger", "Configuration"];

    [Fact]
    public void T1_Contenedor_ServiciosTransversales_RegistraDobleIdentidadYResuelveSesionActual()
    {
        string dirLogs = CrearDirTemporal();
        string dbPath = Path.Combine(dirLogs, "sicafin-isolated.db");
        try
        {
            using var bootstrap = Bootstrapper.Iniciar(["--environment", "Development"], dirLogs, rutaDbOverride: dbPath);

            Assert.NotNull(bootstrap.Services);

            // 1. Doble identidad de Configuration
            var configFromDI = bootstrap.Services.GetRequiredService<IConfiguration>();
            var configRootFromDI = bootstrap.Services.GetRequiredService<IConfigurationRoot>();
            Assert.Same(bootstrap.Configuration, configFromDI);
            Assert.Same(bootstrap.Configuration, configRootFromDI);

            // 2. ILoggerFactory e ILogger<T> vía AddSerilog
            var loggerFactory = bootstrap.Services.GetRequiredService<ILoggerFactory>();
            var loggerTipado = bootstrap.Services.GetRequiredService<ILogger<CompositionRootTests>>();
            Assert.NotNull(loggerFactory);
            Assert.NotNull(loggerTipado);

            // 3. Serilog.ILogger NO está registrado directamente en DI (Opción G de ownership)
            var serilogDirecto = bootstrap.Services.GetService<Serilog.ILogger>();
            Assert.Null(serilogDirecto);

            // 4. SesionActual registrada como Singleton (holder reactivo sin identidad)
            var sesion1 = bootstrap.Services.GetRequiredService<SesionActual>();
            var sesion2 = bootstrap.Services.GetRequiredService<SesionActual>();
            Assert.NotNull(sesion1);
            Assert.Same(sesion1, sesion2);
            Assert.False(sesion1.Autenticado);

            // 5. Presencia de MediatR / ISender en Fase 5 (incorporado mediante infraestructura)
            Assert.NotNull(bootstrap.Services.GetService(Type.GetType("MediatR.IMediator, MediatR") ?? typeof(object)));
            Assert.NotNull(bootstrap.Services.GetService(Type.GetType("MediatR.ISender, MediatR") ?? typeof(object)));
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            EliminarDirTemporal(dirLogs);
        }
    }

    [Fact]
    public void T2_Contenedor_ConDependenciaFaltante_LanzaFatalBootstrapExceptionPorValidateOnBuild()
    {
        string dirLogs = CrearDirTemporal();
        try
        {
            // Registrar servicio con dependencia faltante forzando fallo en ValidateOnBuild
            Assert.Throws<FatalBootstrapException>(() =>
                Bootstrapper.Iniciar(["--environment", "Development"], dirLogs, services =>
                {
                    services.AddTransient<ConsumidorPrueba>();
                }));
        }
        finally
        {
            EliminarDirTemporal(dirLogs);
        }
    }

    [Fact]
    public void T3_Contenedor_ConCaptiveDependency_LanzaFatalBootstrapExceptionPorValidateScopes()
    {
        string dirLogs = CrearDirTemporal();
        try
        {
            // Registrar Singleton que captura un Scoped de prueba para forzar fallo en ValidateScopes
            Assert.Throws<FatalBootstrapException>(() =>
                Bootstrapper.Iniciar(["--environment", "Development"], dirLogs, services =>
                {
                    services.AddScoped<ServicioScopedPrueba>();
                    services.AddSingleton<ConsumidorSingletonCaptivePrueba>();
                }));
        }
        finally
        {
            EliminarDirTemporal(dirLogs);
        }
    }

    [Fact]
    public void T4_BootstrapResult_Dispose_LiberaServiciosLoggerYConfiguracionEnOrdenInverso()
    {
        var eventosLiberacion = new List<string>();

        var espiaConfig = new SpyConfigurationDisposable(() => eventosLiberacion.Add("Configuration"));
        var espiaLogger = new SpyLoggerDisposable(() => eventosLiberacion.Add("Logger"));
        var espiaServices = new SpyServiceProviderDisposable(() => eventosLiberacion.Add("Services"));

        // Act
        var resultado = new BootstrapResult(espiaConfig, "Development", espiaLogger, espiaServices);
        resultado.Dispose();

        // Assert: orden estrictamente inverso [Services, Logger, Configuration]
        Assert.Equal(OrdenEsperadoLiberacion, eventosLiberacion);
        Assert.True(resultado.Disposed);

        // Idempotencia: segunda llamada es no-op garantizado
        resultado.Dispose();
        Assert.Equal(3, eventosLiberacion.Count);
    }

    [Fact]
    public void T5_IntegracionLogging_MicrosoftExtensionsLogging_CanalizaTrazasHaciaSerilog()
    {
        string dirLogs = CrearDirTemporal();
        string dbPath = Path.Combine(dirLogs, "sicafin-isolated.db");
        const string mensajeDiagnostico = "Traza emitida a través de ILogger<T> de Microsoft.Extensions.Logging";

        try
        {
            using (var bootstrap = Bootstrapper.Iniciar(["--environment", "Development"], dirLogs, rutaDbOverride: dbPath))
            {
                var loggerGenerico = bootstrap.Services.GetRequiredService<ILogger<CompositionRootTests>>();
                loggerGenerico.LogInformation(mensajeDiagnostico);
            }

            string contenidoLog = LeerContenidoLogs(dirLogs);
            Assert.Contains(mensajeDiagnostico, contenidoLog);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            EliminarDirTemporal(dirLogs);
        }
    }

    [Fact]
    public void T6_AntiServiceLocator_ContenedorNoPublicadoGlobalmente_AppServiciosPermaneceDormido()
    {
        string dirLogs = CrearDirTemporal();
        string dbPath = Path.Combine(dirLogs, "sicafin-isolated.db");
        try
        {
            using var bootstrap = Bootstrapper.Iniciar(["--environment", "Development"], dirLogs, rutaDbOverride: dbPath);

            // El contenedor reside exclusivamente en BootstrapResult
            Assert.NotNull(bootstrap.Services);

            // F4 no publica el IServiceProvider en App.Servicios ni introduce una nueva publicación estática
            Assert.Null(App.Servicios);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            EliminarDirTemporal(dirLogs);
        }
    }

    [Fact]
    public void T7_Bootstrapper_FalloEnConfiguracionContenedor_RegistraEventoFatalYLiberaRecursos()
    {
        string dirLogs = CrearDirTemporal();
        try
        {
            var ex = Assert.Throws<FatalBootstrapException>(() =>
                Bootstrapper.Iniciar(["--environment", "Development"], dirLogs, services =>
                {
                    services.AddTransient<ConsumidorPrueba>();
                }));

            // Comprueba que no hay doble envoltura: la excepción primaria de DI es directamente InnerException
            Assert.NotNull(ex.InnerException);
            Assert.IsNotType<FatalBootstrapException>(ex.InnerException);

            // Comprueba que el registro Fatal ocurrió en archivo antes de la liberación de recursos
            string contenidoLog = LeerContenidoLogs(dirLogs);
            Assert.Contains("[FTL]", contenidoLog);
            Assert.Contains("Fallo crítico no recuperable al configurar el contenedor de dependencias.", contenidoLog);
        }
        finally
        {
            EliminarDirTemporal(dirLogs);
        }
    }

    [Fact]
    public async System.Threading.Tasks.Task TransferirDesdeLibreta_ResuelvePantallaEnContenedorRealYCargaOrigen()
    {
        var dir = CrearDirTemporal();
        try
        {
            await HeadlessAvalonia.EjecutarAsync(async () =>
            {
                var cuenta = new CuentaAhorroDto(Guid.NewGuid(), "AHO-01-000012", Guid.NewGuid(),
                    Guid.NewGuid(), Guid.NewGuid(), 4, 1009, "Activa", new DateOnly(2026, 1, 1),
                    new DateOnly(2026, 1, 1), null, null, [], SaldoDisponible: 1009);
                var mediator = Substitute.For<IMediator>();
                mediator.Send(Arg.Any<ObtenerCuentaAhorro>(), Arg.Any<CancellationToken>())
                    .Returns(Resultado<CuentaAhorroDto>.Exitoso(cuenta));
                using var bootstrap = Bootstrapper.Iniciar(["--environment", "Development"], dir,
                    services => services.AddSingleton(mediator), rutaDbOverride: Path.Combine(dir, "transferencia.db"));
                using var scope = bootstrap.Services.CreateScope();
                var store = scope.ServiceProvider.GetRequiredService<NavigationStore>();
                var factory = scope.ServiceProvider.GetRequiredService<IViewModelFactory>();
                var navegador = new ShellNavigator(store, new SidebarViewModel("test", "Usuario", _ => true),
                    factory, "test", "Usuario", _ => true);
                store.NavegacionSolicitada += (ruta, parametro) => Assert.True(navegador.NavegarA(ruta, parametro, out _));
                var ficha = factory.Crear<AhorroFichaViewModel>();
                ficha.Cuenta = cuenta;
                ficha.TransferirCommand.Execute(null);
                var destino = Assert.IsType<AhorroTransferenciaViewModel>(store.CurrentViewModel);
                await destino.CargaActual;
                Assert.Equal(cuenta.NumeroCuenta, destino.NumeroCuentaOrigen);
                Assert.Equal(cuenta, destino.CuentaOrigen);
                Assert.False(destino.MostrarRecibo);
                Assert.IsType<AhorroTransferenciaView>(new ViewLocator().Build(destino));
                await mediator.DidNotReceive().Send(
                    Arg.Any<SICAFIN.Application.Ahorros.Comandos.TransferirEntreCuentasAhorro>(),
                    Arg.Any<CancellationToken>());
            });
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            EliminarDirTemporal(dir);
        }
    }

    // Componentes y fakes auxiliares observables
    private interface IServicioFaltantePrueba;
    private sealed class ConsumidorPrueba(IServicioFaltantePrueba servicio)
    {
        public IServicioFaltantePrueba Servicio => servicio;
    }

    private sealed class ServicioScopedPrueba;
    private sealed class ConsumidorSingletonCaptivePrueba(ServicioScopedPrueba scoped)
    {
        public ServicioScopedPrueba Scoped => scoped;
    }

    private sealed class SpyServiceProviderDisposable(Action onDispose) : IServiceProvider, IDisposable
    {
        public object? GetService(Type serviceType) => null;
        public void Dispose() => onDispose();
    }

    private sealed class SpyLoggerDisposable(Action onDispose) : Serilog.ILogger, IDisposable
    {
        public void Write(LogEvent logEvent) { }
        public void Dispose() => onDispose();
    }

    private sealed class SpyConfigurationDisposable(Action onDispose) : IConfigurationRoot, IDisposable
    {
        public string? this[string key] { get => null; set { } }
        public IEnumerable<IConfigurationProvider> Providers => Array.Empty<IConfigurationProvider>();
        public IEnumerable<IConfigurationSection> GetChildren() => Array.Empty<IConfigurationSection>();
        public IChangeToken GetReloadToken() => new CancellationChangeToken(CancellationToken.None);
        public IConfigurationSection GetSection(string key) =>
            new ConfigurationSection(new ConfigurationRoot(new List<IConfigurationProvider>()), key);
        public void Reload() { }
        public void Dispose() => onDispose();
    }

    private static string LeerContenidoLogs(string dirLogs)
    {
        string[] archivos = Directory.GetFiles(dirLogs, "sicafin-*.log");
        if (archivos.Length == 0)
        {
            return string.Empty;
        }

        using var fs = new FileStream(archivos[0], FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = new StreamReader(fs);
        return reader.ReadToEnd();
    }

    private static string CrearDirTemporal()
    {
        string path = Path.Combine(CarpetasPrueba.Raiz, "SICAFIN_F4_" + Guid.NewGuid().ToString("N"));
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
}
