using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Extensions.Configuration;
using SICAFIN.Desktop;
using SICAFIN.Desktop.Bootstrap;
using Xunit;

using SICAFIN.Tests.Soporte;

namespace SICAFIN.Tests.Arranque;

[Collection("BootstrapLifecycle")]
public sealed class DesktopLoggingTests
{
    [Fact]
    public void Logging_Development_RegistraMensajesDebugEInformation()
    {
        string dirLogs = CrearDirTemporal();
        try
        {
            var config = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Serilog:MinimumLevel:Default"] = "Debug"
                })
                .Build();

            var logger = LoggingConfigurator.Configurar(config, dirLogs);
            logger.Debug("Mensaje de depuración en desarrollo");
            logger.Information("Mensaje informativo en desarrollo");

            // Dispose determinista del logger para vaciar buffers a disco
            (logger as IDisposable)?.Dispose();

            string contenidoLog = LeerContenidoLogs(dirLogs);
            Assert.Contains("Mensaje de depuración en desarrollo", contenidoLog);
            Assert.Contains("Mensaje informativo en desarrollo", contenidoLog);
        }
        finally
        {
            EliminarDirTemporal(dirLogs);
        }
    }

    [Fact]
    public void Logging_Production_FiltraMensajesDebugYRegistraInformation()
    {
        string dirLogs = CrearDirTemporal();
        try
        {
            var config = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Serilog:MinimumLevel:Default"] = "Information"
                })
                .Build();

            var logger = LoggingConfigurator.Configurar(config, dirLogs);
            logger.Debug("Mensaje de depuración que no debe persistir");
            logger.Information("Mensaje informativo que sí debe persistir");

            // Dispose determinista del logger para vaciar buffers a disco
            (logger as IDisposable)?.Dispose();

            string contenidoLog = LeerContenidoLogs(dirLogs);
            Assert.DoesNotContain("Mensaje de depuración que no debe persistir", contenidoLog);
            Assert.Contains("Mensaje informativo que sí debe persistir", contenidoLog);
        }
        finally
        {
            EliminarDirTemporal(dirLogs);
        }
    }

    [Fact]
    public void LoggingConfigurator_ConNivelInvalidoEnConfiguracion_LanzaFatalBootstrapException()
    {
        string dirLogs = CrearDirTemporal();
        try
        {
            var config = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Serilog:MinimumLevel:Default"] = "NivelTotalmenteInvalido"
                })
                .Build();

            Assert.Throws<FatalBootstrapException>(() =>
                LoggingConfigurator.Configurar(config, dirLogs));
        }
        finally
        {
            EliminarDirTemporal(dirLogs);
        }
    }

    [Fact]
    public void Bootstrapper_Iniciar_EmiteEventoInicialConEntorno()
    {
        string dirLogs = CrearDirTemporal();
        try
        {
            string dbPath = Path.Combine(dirLogs, "sicafin-f3-t4.db");
            using (var bootstrap = Bootstrapper.Iniciar(["--environment", "Development"], dirLogs, rutaDbOverride: dbPath))
            {
                Assert.NotNull(bootstrap.Logger);
                Assert.Equal("Development", bootstrap.EnvironmentName);
            }

            string contenidoLog = LeerContenidoLogs(dirLogs);
            Assert.Contains("Iniciando SICAFIN.Desktop en entorno Development", contenidoLog);
        }
        finally
        {
            EliminarDirTemporal(dirLogs);
        }
    }

    [Fact]
    public void LoggingSeguro_Allowlist_VerificaQueSecretosPlantadosNuncaAparecenEnLog()
    {
        string dirLogs = CrearDirTemporal();
        const string secretoPlantado = "CLAVE_ULTRA_SECRETA_SQLCIPHER_987654";
        var envOriginal = Environment.GetEnvironmentVariable("SICAFIN_Database__Password");

        try
        {
            Environment.SetEnvironmentVariable("SICAFIN_Database__Password", secretoPlantado);

            string dbPath = Path.Combine(dirLogs, "sicafin-f3-secret.db");
            using (var bootstrap = Bootstrapper.Iniciar(["--environment", "Development"], dirLogs, rutaDbOverride: dbPath))
            {
                Assert.NotNull(bootstrap.Logger);
            }

            string contenidoLog = LeerContenidoLogs(dirLogs);

            // Guardrail: el secreto jamás debe ser persistido en el archivo de log
            Assert.DoesNotContain(secretoPlantado, contenidoLog);

            // Presencia del catálogo fijo de eventos autorizados
            Assert.Contains("Iniciando SICAFIN.Desktop en entorno Development", contenidoLog);
        }
        finally
        {
            Environment.SetEnvironmentVariable("SICAFIN_Database__Password", envOriginal);
            EliminarDirTemporal(dirLogs);
        }
    }

    [Fact]
    public void CrashReporting_FatalBootstrapExceptionEnDi_PersisteDetalleEnLogAntesDeDispose()
    {
        string dirLogs = CrearDirTemporal();
        var originalDbKey = Environment.GetEnvironmentVariable("SICAFIN_DB_KEY");

        try
        {
            Environment.SetEnvironmentVariable("SICAFIN_DB_KEY", null);

            // Act: Production sin clave → FatalBootstrapException después de crear el logger
            int exitCode = Program.EjecutarArranque(
                ["--environment", "Production"],
                _ => { },
                dirLogs);

            // Assert
            Assert.Equal(1, exitCode);

            string contenido = LeerContenidoLogs(dirLogs);
            Assert.NotEmpty(contenido);
            Assert.Contains("[FTL]", contenido);
            Assert.Contains("Fallo fatal en la configuración del arranque.", contenido);
            Assert.Contains("La clave de base de datos es obligatoria para el entorno 'Production'", contenido);
        }
        finally
        {
            Environment.SetEnvironmentVariable("SICAFIN_DB_KEY", originalDbKey);
            EliminarDirTemporal(dirLogs);
        }
    }

    [Fact]
    public void CrashReporting_EstadoB_FalloPostLogger_RegistraEventoFatalYLiberaArchivo()
    {
        string dirLogs = CrearDirTemporal();
        const string mensajeErrorOperativo = "Fallo simulado en hook operativo post-logger";

        try
        {
            string dbPath = Path.Combine(dirLogs, "sicafin-f3-estadob.db");

            // Act: Estado B donde el logger ya fue adquirido pero falla el flujo operativo posterior
            int exitCode = Program.EjecutarArranque(
                ["--environment", "Development", "--Database:Path", dbPath],
                _ => throw new InvalidOperationException(mensajeErrorOperativo),
                dirLogs);

            // Assert: Código de salida fatal
            Assert.Equal(1, exitCode);

            // Verificar que el archivo existe y es legible tras Dispose determinista
            string[] archivosLog = Directory.GetFiles(dirLogs, "sicafin-*.log");
            Assert.NotEmpty(archivosLog);

            string archivo = archivosLog[0];
            Assert.True(File.Exists(archivo));

            string contenido = File.ReadAllText(archivo);
            Assert.Contains("[FTL]", contenido);
            Assert.Contains("Fallo crítico no recuperable durante el ciclo de vida de la aplicación.", contenido);
            Assert.Contains(mensajeErrorOperativo, contenido);
        }
        finally
        {
            EliminarDirTemporal(dirLogs);
        }
    }

    [Fact]
    public void CrashReporting_EstadoA_FalloPreLogger_RetornaUnoSinGenerarArchivoCrashLogHuerfano()
    {
        string dirLogs = CrearDirTemporal();
        string rutaCrashHuerfanoRaiz = Path.Combine(Directory.GetCurrentDirectory(), "crash.log");
        string rutaCrashHuerfanoDesktop = Path.Combine(Directory.GetCurrentDirectory(), "SICAFIN.Desktop", "crash.log");

        try
        {
            // Act: Estado A (entorno inválido lanza FatalBootstrapException antes de adquirir ILogger)
            int exitCode = Program.EjecutarArranque(
                ["--environment", "Testing"],
                _ => { },
                dirLogs);

            // Assert: Código de salida fatal
            Assert.Equal(1, exitCode);

            // Estado A: ningún archivo de log debió crearse en el directorio aislado
            Assert.Empty(Directory.GetFiles(dirLogs, "sicafin-*.log"));

            // Verificar ausencia total de archivos crash.log huérfanos
            Assert.False(File.Exists(rutaCrashHuerfanoRaiz), "No debe generarse crash.log en la raíz");
            Assert.False(File.Exists(rutaCrashHuerfanoDesktop), "No debe generarse crash.log en SICAFIN.Desktop");
        }
        finally
        {
            EliminarDirTemporal(dirLogs);
        }
    }

    [Fact]
    public void Logging_ArchivoSaturado_RotaYConservaNuevosEventos()
    {
        string dirLogs = CrearDirTemporal();
        try
        {
            string archivo = Path.Combine(dirLogs, $"sicafin-{DateTime.Now:yyyyMMdd}.log");
            using (var stream = File.Create(archivo)) stream.SetLength(10_485_761);
            var config = new ConfigurationBuilder().Build();
            using var logger = LoggingConfigurator.Configurar(config, dirLogs) as IDisposable;
            Assert.NotNull(logger);
            ((Serilog.ILogger)logger).Information("Evento posterior al límite de tamaño");
            logger.Dispose();
            var nuevos = Directory.GetFiles(dirLogs, "sicafin-*.log").Where(p => p != archivo).ToArray();
            Assert.NotEmpty(nuevos);
            Assert.Contains(nuevos, p => File.ReadAllText(p).Contains("Evento posterior al límite de tamaño"));
        }
        finally { EliminarDirTemporal(dirLogs); }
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
        string path = Path.Combine(CarpetasPrueba.Raiz, "SICAFIN_F3_" + Guid.NewGuid().ToString("N"));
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
