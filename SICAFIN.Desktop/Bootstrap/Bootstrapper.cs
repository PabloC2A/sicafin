using System;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Serilog;

namespace SICAFIN.Desktop.Bootstrap;

public static class Bootstrapper
{
    public static BootstrapResult Iniciar(
        string[] args,
        string? rutaLogsOverride = null,
        Action<IServiceCollection>? configureServicesOverride = null)
    {
        string environment = EnvironmentDetector.Detectar(args);
        IConfigurationRoot configuration = ConfigurationLoader.Cargar(environment, args, AppContext.BaseDirectory);
        Serilog.ILogger logger = LoggingConfigurator.Configurar(configuration, rutaLogsOverride);

        logger.Information("Iniciando SICAFIN.Desktop en entorno {Environment}", environment);

        IServiceProvider services;
        try
        {
            services = DependencyInjectionConfigurator.Configurar(configuration, logger, configureServicesOverride);
        }
        catch (Exception ex)
        {
            logger.Fatal(ex, "Fallo crítico no recuperable al configurar el contenedor de dependencias.");
            try { (logger as IDisposable)?.Dispose(); } catch { }
            try { (configuration as IDisposable)?.Dispose(); } catch { }
            throw new FatalBootstrapException("Error crítico al construir el contenedor de inyección de dependencias.", ex);
        }

        logger.Information("Contenedor de dependencias inicializado y validado con éxito.");
        return new BootstrapResult(configuration, environment, logger, services);
    }
}
