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
        Action<IServiceCollection>? configureServicesOverride = null,
        string? rutaDbOverride = null,
        string? claveDbOverride = null,
        string? claveAdminOverride = null)
    {
        ArgumentNullException.ThrowIfNull(args);

        string environment = EnvironmentDetector.Detectar(args);
        IConfigurationRoot configuration = ConfigurationLoader.Cargar(environment, args, AppContext.BaseDirectory);
        Serilog.ILogger logger = LoggingConfigurator.Configurar(configuration, rutaLogsOverride);

        logger.Information("Iniciando SICAFIN.Desktop en entorno {Environment}", environment);

        IServiceProvider services;
        try
        {
            services = DependencyInjectionConfigurator.Configurar(
                configuration,
                environment,
                args,
                logger,
                configureServicesOverride,
                rutaDbOverride,
                claveDbOverride);
        }
        catch (FatalBootstrapException ex)
        {
            // El detalle del fail-fast debe quedar en el log ANTES de liberar el sink:
            // Program aún no tiene BootstrapResult (bootstrap == null) y no podrá loguear.
            try { logger.Fatal(ex, "Fallo fatal en la configuración del arranque."); } catch { }
            try { (logger as IDisposable)?.Dispose(); } catch { }
            try { (configuration as IDisposable)?.Dispose(); } catch { }
            throw;
        }
        catch (Exception ex)
        {
            logger.Fatal(ex, "Fallo crítico no recuperable al configurar el contenedor de dependencias.");
            try { (logger as IDisposable)?.Dispose(); } catch { }
            try { (configuration as IDisposable)?.Dispose(); } catch { }

            Exception causa = (ex is AggregateException agg && agg.InnerExceptions.Count == 1)
                ? agg.InnerExceptions[0]
                : ex;

            throw new FatalBootstrapException("Error crítico al construir el contenedor de inyección de dependencias.", causa);
        }

        logger.Information("Contenedor de dependencias inicializado y validado con éxito.");

        // Ámbito efímero único para inicialización técnica e identidad
        using var scope = services.CreateScope();

        // 1. Fase 6: Inicialización y verificación de persistencia (DATABASE READY)
        try
        {
            var dbInitializer = scope.ServiceProvider.GetRequiredService<DatabaseReadinessInitializer>();
            dbInitializer.Initialize();
        }
        catch (FatalBootstrapException ex)
        {
            try { logger.Fatal(ex, "Fallo fatal al inicializar la base de datos."); } catch { }
            try { (services as IDisposable)?.Dispose(); } catch { }
            try { (logger as IDisposable)?.Dispose(); } catch { }
            try { (configuration as IDisposable)?.Dispose(); } catch { }
            throw;
        }
        catch (Exception ex)
        {
            logger.Fatal(ex, "Fallo crítico no recuperable al inicializar la base de datos.");
            try { (services as IDisposable)?.Dispose(); } catch { }
            try { (logger as IDisposable)?.Dispose(); } catch { }
            try { (configuration as IDisposable)?.Dispose(); } catch { }

            Exception causa = (ex is AggregateException agg && agg.InnerExceptions.Count == 1)
                ? agg.InnerExceptions[0]
                : ex;

            throw new FatalBootstrapException("Error crítico al inicializar la persistencia y base de datos.", causa, exitCode: 1);
        }

        // 2. Fase 7: Aprovisionamiento y verificación de identidad (IDENTITY READY)
        try
        {
            var identityInitializer = scope.ServiceProvider.GetRequiredService<IdentityProvisioningInitializer>();
            identityInitializer.ProvisionIdentity(environment, args, claveAdminOverride);
        }
        catch (FatalBootstrapException ex)
        {
            logger.Fatal(ex, "Fallo fatal en aprovisionamiento de identidad (Fase 7): {Mensaje}", ex.Message);
            try { (services as IDisposable)?.Dispose(); } catch { }
            try { (logger as IDisposable)?.Dispose(); } catch { }
            try { (configuration as IDisposable)?.Dispose(); } catch { }
            throw;
        }
        catch (Exception ex)
        {
            logger.Fatal(ex, "Fallo crítico no recuperable al aprovisionar la identidad del sistema (Fase 7).");
            try { (services as IDisposable)?.Dispose(); } catch { }
            try { (logger as IDisposable)?.Dispose(); } catch { }
            try { (configuration as IDisposable)?.Dispose(); } catch { }

            Exception causa = (ex is AggregateException agg && agg.InnerExceptions.Count == 1)
                ? agg.InnerExceptions[0]
                : ex;

            throw new FatalBootstrapException("Error crítico al aprovisionar la identidad del sistema (Fase 7).", causa, exitCode: 1);
        }

        return new BootstrapResult(configuration, environment, logger, services, databaseReady: true, identityReady: true);
    }
}
