using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FluentValidation;
using MediatR;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Primitives;
using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Behaviors;
using SICAFIN.Application.Reporting;
using SICAFIN.Application.Respaldo;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Desktop;
using SICAFIN.Desktop.Bootstrap;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Aportes;
using SICAFIN.Domain.Auditoria;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Notificaciones;
using SICAFIN.Domain.Personal;
using SICAFIN.Domain.Productos;
using SICAFIN.Domain.Seguridad;
using SICAFIN.Infrastructure.Persistence;
using SICAFIN.Infrastructure.Persistence.Interceptors;
using SICAFIN.Infrastructure.Security;
using Xunit;

using SICAFIN.Tests.Soporte;

namespace SICAFIN.Tests.Arranque;

[Collection("BootstrapLifecycle")]
public sealed class DatabaseInfrastructureTests
{
    private static readonly string[] OrdenEsperadoLiberacion = ["Services", "Logger", "Configuration"];

    [Fact]
    public void T1_Infraestructura_RegistradaEnContenedor_ResuelveServiciosCompletos()
    {
        string dirLogs = CrearDirTemporal();
        try
        {
            string dbPath = Path.Combine(dirLogs, "sicafin-test.db");
            using var bootstrap = Bootstrapper.Iniciar(["--environment", "Development"], dirLogs, rutaDbOverride: dbPath);
            Assert.NotNull(bootstrap.Services);

            using var scope = bootstrap.Services.CreateScope();
            var sp = scope.ServiceProvider;

            // 1. Interceptores EF Core (Singleton)
            Assert.NotNull(sp.GetRequiredService<IntegridadContableInterceptor>());
            Assert.NotNull(sp.GetRequiredService<InmutabilidadFinancieraInterceptor>());

            // 2. Contexto de Datos (Scoped)
            Assert.NotNull(sp.GetRequiredService<SicafinDbContext>());

            // 3. Unidad de Trabajo (Scoped)
            Assert.NotNull(sp.GetRequiredService<IUnitOfWork>());

            // 4. Catálogo de 45 Repositorios y Secuencias de Dominio (Scoped)
            Assert.NotNull(sp.GetRequiredService<IClienteRepositorio>());
            Assert.NotNull(sp.GetRequiredService<IUsuarioRepositorio>());
            Assert.NotNull(sp.GetRequiredService<IRolRepositorio>());
            Assert.NotNull(sp.GetRequiredService<ICuentaContableRepositorio>());
            Assert.NotNull(sp.GetRequiredService<IAsientoRepositorio>());
            Assert.NotNull(sp.GetRequiredService<IPeriodoRepositorio>());
            Assert.NotNull(sp.GetRequiredService<IMapeoRolProductoRepositorio>());
            Assert.NotNull(sp.GetRequiredService<IMapeoRolCreditoRepositorio>());
            Assert.NotNull(sp.GetRequiredService<IMapeoRolAporteRepositorio>());
            Assert.NotNull(sp.GetRequiredService<IConfiguracionRepositorio>());
            Assert.NotNull(sp.GetRequiredService<IMonedaRepositorio>());
            Assert.NotNull(sp.GetRequiredService<IFondoRepositorio>());
            Assert.NotNull(sp.GetRequiredService<IGrupoImpuestoRepositorio>());
            Assert.NotNull(sp.GetRequiredService<ICanastaMoraRepositorio>());
            Assert.NotNull(sp.GetRequiredService<IRangoMoraRepositorio>());
            Assert.NotNull(sp.GetRequiredService<ICalendarioRepositorio>());
            Assert.NotNull(sp.GetRequiredService<IServicioExternoRepositorio>());
            Assert.NotNull(sp.GetRequiredService<IProcesoProgramadoRepositorio>());
            Assert.NotNull(sp.GetRequiredService<IEjecucionProcesoRepositorio>());
            Assert.NotNull(sp.GetRequiredService<IResumenAnualRepositorio>());
            Assert.NotNull(sp.GetRequiredService<IMedioPagoRepositorio>());
            Assert.NotNull(sp.GetRequiredService<ICargoRepositorio>());
            Assert.NotNull(sp.GetRequiredService<IFeriadoRepositorio>());
            Assert.NotNull(sp.GetRequiredService<IPersonalRepositorio>());
            Assert.NotNull(sp.GetRequiredService<IProductoAhorroRepositorio>());
            Assert.NotNull(sp.GetRequiredService<IProductoCreditoRepositorio>());
            Assert.NotNull(sp.GetRequiredService<IProductoAporteRepositorio>());
            Assert.NotNull(sp.GetRequiredService<ICajaRepositorio>());
            Assert.NotNull(sp.GetRequiredService<ITurnoCajaRepositorio>());
            Assert.NotNull(sp.GetRequiredService<ISecuenciaCuenta>());
            Assert.NotNull(sp.GetRequiredService<ICuentaAhorroRepositorio>());
            Assert.NotNull(sp.GetRequiredService<ICuentaAporteRepositorio>());
            Assert.NotNull(sp.GetRequiredService<ICreditoRepositorio>());
            Assert.NotNull(sp.GetRequiredService<ICargoClienteRepositorio>());
            Assert.NotNull(sp.GetRequiredService<ICifradorClaves>());
            Assert.NotNull(sp.GetRequiredService<ISecuenciaNumeroCliente>());
            Assert.NotNull(sp.GetRequiredService<ISucursalRepositorio>());
            Assert.NotNull(sp.GetRequiredService<IAuditoriaRepositorio>());
            Assert.NotNull(sp.GetRequiredService<ICierreContableRepositorio>());
            Assert.NotNull(sp.GetRequiredService<IMapeoMedioPagoCuentaRepositorio>());
            Assert.NotNull(sp.GetRequiredService<IMapeoProductoCanastaRepositorio>());
            Assert.NotNull(sp.GetRequiredService<IEtiquetaMoraRepositorio>());
            Assert.NotNull(sp.GetRequiredService<IPausaMoraRepositorio>());
            Assert.NotNull(sp.GetRequiredService<IProvisionCarteraRepositorio>());
            Assert.NotNull(sp.GetRequiredService<ISolicitudReestructuraRepositorio>());
            Assert.NotNull(sp.GetRequiredService<INotificacionRepositorio>());
            Assert.NotNull(sp.GetRequiredService<IHistorialOficialRepositorio>());
            Assert.NotNull(sp.GetRequiredService<IVerificacionBuroRepositorio>());

            // 5. Servicios de Infraestructura Específicos
            Assert.NotNull(sp.GetRequiredService<IServicioRespaldo>());
            Assert.NotNull(sp.GetRequiredService<IServicioReportes>());
            Assert.NotNull(sp.GetRequiredService<IFechaOperativa>());
        }
        finally
        {
            EliminarDirTemporal(dirLogs);
        }
    }

    [Fact]
    public void T2_MediatR_PipelineYValidadores_ResuelvenCorrectamente()
    {
        string dirLogs = CrearDirTemporal();
        try
        {
            string dbPath = Path.Combine(dirLogs, "sicafin-test.db");
            using var bootstrap = Bootstrapper.Iniciar(["--environment", "Development"], dirLogs, rutaDbOverride: dbPath);
            Assert.NotNull(bootstrap.Services);

            using var scope = bootstrap.Services.CreateScope();
            var sp = scope.ServiceProvider;

            // 1. Mensajería MediatR
            var mediator = sp.GetService<IMediator>();
            var sender = sp.GetService<ISender>();
            var publisher = sp.GetService<IPublisher>();
            Assert.NotNull(mediator);
            Assert.NotNull(sender);
            Assert.NotNull(publisher);

            // 2. Open Behaviors registrados
            var behaviors = sp.GetServices<IPipelineBehavior<AutenticarUsuario, Resultado<SesionDto>>>().ToList();
            Assert.NotEmpty(behaviors);
            Assert.Contains(behaviors, b => b.GetType().GetGenericTypeDefinition() == typeof(AuditLoggingBehavior<,>));
            Assert.Contains(behaviors, b => b.GetType().GetGenericTypeDefinition() == typeof(ValidationBehavior<,>));

            // 3. Validadores FluentValidation
            var validator = sp.GetService<IValidator<AutenticarUsuario>>();
            Assert.NotNull(validator);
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
            // Act: Intentar registrar un Singleton que capture un servicio Scoped de infraestructura
            var ex = Assert.Throws<FatalBootstrapException>(() =>
                Bootstrapper.Iniciar(
                    ["--environment", "Development"],
                    dirLogs,
                    services => services.AddSingleton<ConsumidorSingletonCaptivePrueba>()));

            // Assert: ValidateScopes detiene captive dependencies con InvalidOperationException como causa interna
            Assert.NotNull(ex.InnerException);
            Assert.IsType<InvalidOperationException>(ex.InnerException);

            // Assert: ValidateScopes detiene captive dependencies con InvalidOperationException como causa interna
            Assert.NotNull(ex.InnerException);
            Assert.IsType<InvalidOperationException>(ex.InnerException);
            Assert.Contains("scoped", ex.InnerException.Message, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            EliminarDirTemporal(dirLogs);
        }
    }

    [Fact]
    public void T4_GestionSecretos_EnProduccion_SinClave_LanzaFatalBootstrapException()
    {
        string dirLogs = CrearDirTemporal();
        var originalDbKey = Environment.GetEnvironmentVariable("SICAFIN_DB_KEY");

        try
        {
            Environment.SetEnvironmentVariable("SICAFIN_DB_KEY", null);
            var args = new[] { "--environment", "Production" };

            var ex = Assert.Throws<FatalBootstrapException>(() => Bootstrapper.Iniciar(args, dirLogs));
            Assert.Equal(1, ex.ExitCode);
        }
        finally
        {
            Environment.SetEnvironmentVariable("SICAFIN_DB_KEY", originalDbKey);
            EliminarDirTemporal(dirLogs);
        }
    }

    [Fact]
    public void T5_GestionSecretos_EnProduccion_ConClaveCorta_LanzaFatalBootstrapException()
    {
        string dirLogs = CrearDirTemporal();
        var originalDbKey = Environment.GetEnvironmentVariable("SICAFIN_DB_KEY");

        try
        {
            Environment.SetEnvironmentVariable("SICAFIN_DB_KEY", null);
            var args = new[] { "--environment", "Production", "--Database:Key", "1234567" };

            var ex = Assert.Throws<FatalBootstrapException>(() => Bootstrapper.Iniciar(args, dirLogs));
            Assert.Equal(1, ex.ExitCode);
        }
        finally
        {
            Environment.SetEnvironmentVariable("SICAFIN_DB_KEY", originalDbKey);
            EliminarDirTemporal(dirLogs);
        }
    }

    [Fact]
    public void T6_GestionSecretos_EnDesarrollo_SinClave_AplicaClaveRespaldoDesarrollo()
    {
        string dirLogs = CrearDirTemporal();
        var originalDbKey = Environment.GetEnvironmentVariable("SICAFIN_DB_KEY");

        try
        {
            Environment.SetEnvironmentVariable("SICAFIN_DB_KEY", null);
            var args = new[] { "--environment", "Development" };
            string dbPath = Path.Combine(dirLogs, "sicafin-test.db");

            using var bootstrap = Bootstrapper.Iniciar(args, dirLogs, rutaDbOverride: dbPath);
            Assert.NotNull(bootstrap.Services);
            Assert.False(bootstrap.Disposed);
        }
        finally
        {
            Environment.SetEnvironmentVariable("SICAFIN_DB_KEY", originalDbKey);
            EliminarDirTemporal(dirLogs);
        }
    }

    [Fact]
    public void T7_DisposicionDeterminista_LiberaRecursosEnOrdenInversoEIdempotente()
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
    public void T8_Observabilidad_ArranqueRegistraConfiguracionSinExponerSecretos()
    {
        string tempDir = CrearDirTemporal();
        string dirLogs = Path.Combine(tempDir, "logs");
        string dbPath = Path.Combine(tempDir, "sicafin.db");
        const string secretKey = "TEST-SECRET-123456";

        try
        {
            using (var bootstrap = Bootstrapper.Iniciar(
                args: ["--environment", "Development"],
                rutaLogsOverride: dirLogs,
                rutaDbOverride: dbPath,
                claveDbOverride: secretKey))
            {
                Assert.NotNull(bootstrap.Services);
            }

            string[] logFiles = Directory.GetFiles(dirLogs, "sicafin-*.log");
            Assert.NotEmpty(logFiles);

            string logContent = File.ReadAllText(logFiles[0]);

            // Comprueba que la ruta física sí aparece en el log
            Assert.Contains(dbPath, logContent);

            // Comprueba que la clave de cifrado NUNCA se registra en los archivos de log
            Assert.DoesNotContain(secretKey, logContent);
        }
        finally
        {
            EliminarDirTemporal(tempDir);
        }
    }

    [Fact]
    public void T9_SQLCipher_RoundTripConexionCruda_VerificaCifradoFisico()
    {
        // Precondición explícita: inicialización obligatoria de SQLitePCL
        SQLitePCL.Batteries_V2.Init();

        string tempDir = CrearDirTemporal();
        string tempDbPath = Path.Combine(tempDir, "test_encrypted.db");
        const string keyA = "CLAVE-CORRECTA-A-1234";
        const string keyB = "CLAVE-INCORRECTA-B-9999";
        const string expectedValue = "dato_secreto_cifrado";

        try
        {
            // 1. Crear y escribir datos con Clave A mediante conexión cruda
            var builderA = new SqliteConnectionStringBuilder
            {
                DataSource = tempDbPath,
                Password = keyA,
                Mode = SqliteOpenMode.ReadWriteCreate
            };

            using (var conn = new SqliteConnection(builderA.ConnectionString))
            {
                conn.Open();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "CREATE TABLE test_cipher (val TEXT); INSERT INTO test_cipher VALUES ('dato_secreto_cifrado');";
                cmd.ExecuteNonQuery();
            }

            // 2. Reabrir con Clave A y verificar lectura exitosa
            using (var conn = new SqliteConnection(builderA.ConnectionString))
            {
                conn.Open();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT val FROM test_cipher LIMIT 1;";
                var val = cmd.ExecuteScalar() as string;
                Assert.Equal(expectedValue, val);
            }

            // 3. Intentar acceder con Clave B incorrecta: debe fallar en Open() o en la primera lectura
            var builderB = new SqliteConnectionStringBuilder
            {
                DataSource = tempDbPath,
                Password = keyB,
                Mode = SqliteOpenMode.ReadWrite
            };

            Assert.Throws<SqliteException>(() =>
            {
                using var conn = new SqliteConnection(builderB.ConnectionString);
                conn.Open();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT val FROM test_cipher LIMIT 1;";
                cmd.ExecuteScalar();
            });
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            EliminarDirTemporal(tempDir);
        }
    }

    // Clases auxiliares para T3 y T7
    private sealed class ConsumidorSingletonCaptivePrueba
    {
        public ConsumidorSingletonCaptivePrueba(IUnitOfWork uow)
        {
            ArgumentNullException.ThrowIfNull(uow);
        }
    }

    private sealed class SpyServiceProviderDisposable(Action onDispose) : IServiceProvider, IDisposable
    {
        public object? GetService(Type serviceType) => null;
        public void Dispose() => onDispose();
    }

    private sealed class SpyLoggerDisposable(Action onDispose) : Serilog.ILogger, IDisposable
    {
        public void Dispose() => onDispose();
        public void Write(Serilog.Events.LogEvent logEvent) { }
    }

    private sealed class SpyConfigurationDisposable(Action onDispose) : IConfigurationRoot, IDisposable
    {
        public string? this[string key] { get => null; set { } }
        public IEnumerable<IConfigurationProvider> Providers => Array.Empty<IConfigurationProvider>();
        public IEnumerable<IConfigurationSection> GetChildren() => Array.Empty<IConfigurationSection>();
        public IChangeToken GetReloadToken() => new CancellationChangeToken(System.Threading.CancellationToken.None);
        public IConfigurationSection GetSection(string key) =>
            new ConfigurationSection(new ConfigurationRoot(new List<IConfigurationProvider>()), key);
        public void Reload() { }
        public void Dispose() => onDispose();
    }

    private static string CrearDirTemporal()
    {
        string path = Path.Combine(CarpetasPrueba.Raiz, "SICAFIN_F5_" + Guid.NewGuid().ToString("N"));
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
        catch
        {
        }
    }
}
