using System;
using System.Globalization;
using System.IO;
using Microsoft.Extensions.Configuration;
using Serilog;
using Serilog.Events;

namespace SICAFIN.Desktop.Bootstrap;

internal static class LoggingConfigurator
{
    private const string DefaultLogTemplate =
        "[{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {Message:lj}{NewLine}{Exception}";
    private const string DefaultConsoleTemplate =
        "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}";

    internal static Serilog.ILogger Configurar(
        IConfigurationRoot configuration,
        string? rutaDirectorioLogs = null)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        // 1. Resolver nivel de log: JSON gobierna exclusivamente el nivel
        string? nivelTexto = configuration["Serilog:MinimumLevel:Default"];
        LogEventLevel nivel = LogEventLevel.Information;

        if (!string.IsNullOrWhiteSpace(nivelTexto))
        {
            if (!Enum.TryParse<LogEventLevel>(nivelTexto, ignoreCase: true, out nivel))
            {
                throw new FatalBootstrapException($"Nivel de log no reconocido: '{nivelTexto}'.");
            }
        }

        // 2. Resolver directorio de logs (vacío/blanco cae al canónico, nunca a ruta relativa)
        string directorioLogs = string.IsNullOrWhiteSpace(rutaDirectorioLogs)
            ? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "Sicafin",
                "logs")
            : rutaDirectorioLogs;

        try
        {
            Directory.CreateDirectory(directorioLogs);
        }
        catch (Exception ex)
        {
            throw new FatalBootstrapException($"No se pudo crear el directorio de logs en '{directorioLogs}'.", ex);
        }

        string rutaArchivoLog = Path.Combine(directorioLogs, "sicafin-.log");

        // 3. C# construye siempre ambos sinks con parámetros estándar deterministas
        try
        {
            return new LoggerConfiguration()
                .MinimumLevel.Is(nivel)
                .WriteTo.Console(outputTemplate: DefaultConsoleTemplate, formatProvider: CultureInfo.InvariantCulture)
                .WriteTo.File(
                    path: rutaArchivoLog,
                    rollingInterval: RollingInterval.Day,
                    retainedFileCountLimit: 30,
                    fileSizeLimitBytes: 10_485_760,
                    rollOnFileSizeLimit: true,
                    shared: true,
                    outputTemplate: DefaultLogTemplate,
                    formatProvider: CultureInfo.InvariantCulture)
                .CreateLogger();
        }
        catch (Exception ex)
        {
            throw new FatalBootstrapException("Error crítico al inicializar el subsistema de logging.", ex);
        }
    }
}
