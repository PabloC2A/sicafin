using System;
using Microsoft.Extensions.Configuration;
using Serilog;

namespace SICAFIN.Desktop.Bootstrap;

public static class Bootstrapper
{
    public static BootstrapResult Iniciar(string[] args, string? rutaLogsOverride = null)
    {
        string environment = EnvironmentDetector.Detectar(args);
        IConfigurationRoot configuration = ConfigurationLoader.Cargar(environment, args, AppContext.BaseDirectory);
        Serilog.ILogger logger = LoggingConfigurator.Configurar(configuration, rutaLogsOverride);

        logger.Information("Iniciando SICAFIN.Desktop en entorno {Environment}", environment);

        return new BootstrapResult(configuration, environment, logger);
    }
}
