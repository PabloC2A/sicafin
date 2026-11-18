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

        IServiceProvider services = EjecutarFase(
            () => DependencyInjectionConfigurator.Configurar(
                configuration,
                environment,
                args,
                logger,
                configureServicesOverride,
                rutaDbOverride,
                claveDbOverride),
            mensajeFatal: "Fallo fatal en la configuración del arranque.",
            mensajeCritico: "Fallo crítico no recuperable al configurar el contenedor de dependencias.",
            mensajeExcepcion: "Error crítico al construir el contenedor de inyección de dependencias.",
            logger,
            configuration);

        logger.Information("Contenedor de dependencias inicializado y validado con éxito.");

        // Ámbito efímero único para inicialización técnica e identidad
        using var scope = services.CreateScope();

        // 1. Fase 6: Inicialización y verificación de persistencia (DATABASE READY)
        EjecutarFase(
            () => scope.ServiceProvider.GetRequiredService<DatabaseReadinessInitializer>().Initialize(),
            mensajeFatal: "Fallo fatal al inicializar la base de datos.",
            mensajeCritico: "Fallo crítico no recuperable al inicializar la base de datos.",
            mensajeExcepcion: "Error crítico al inicializar la persistencia y base de datos.",
            logger,
            configuration,
            services,
            exitCode: 1);

        // 2. Fase 7: Aprovisionamiento y verificación de identidad (IDENTITY READY)
        EjecutarFase(
            () => scope.ServiceProvider.GetRequiredService<IdentityProvisioningInitializer>()
                .ProvisionIdentity(environment, args, claveAdminOverride),
            mensajeFatal: "Fallo fatal en aprovisionamiento de identidad (Fase 7): {Mensaje}",
            mensajeCritico: "Fallo crítico no recuperable al aprovisionar la identidad del sistema (Fase 7).",
            mensajeExcepcion: "Error crítico al aprovisionar la identidad del sistema (Fase 7).",
            logger,
            configuration,
            services,
            exitCode: 1,
            incluirMensajeFatal: true);

        return new BootstrapResult(configuration, environment, logger, services, databaseReady: true, identityReady: true);
    }

    private static void EjecutarFase(
        Action accion,
        string mensajeFatal,
        string mensajeCritico,
        string mensajeExcepcion,
        Serilog.ILogger logger,
        IConfigurationRoot configuration,
        IServiceProvider? services = null,
        int? exitCode = null,
        bool incluirMensajeFatal = false)
    {
        EjecutarFase<object?>(() =>
        {
            accion();
            return null;
        }, mensajeFatal, mensajeCritico, mensajeExcepcion, logger, configuration, services, exitCode, incluirMensajeFatal);
    }

    private static T EjecutarFase<T>(
        Func<T> accion,
        string mensajeFatal,
        string mensajeCritico,
        string mensajeExcepcion,
        Serilog.ILogger logger,
        IConfigurationRoot configuration,
        IServiceProvider? services = null,
        int? exitCode = null,
        bool incluirMensajeFatal = false)
    {
        try
        {
            return accion();
        }
        catch (FatalBootstrapException ex)
        {
            // El detalle del fail-fast debe quedar en el log ANTES de liberar el sink:
            // Program aún no tiene BootstrapResult (bootstrap == null) y no podrá loguear.
            try
            {
                if (incluirMensajeFatal) logger.Fatal(ex, mensajeFatal, ex.Message);
                else logger.Fatal(ex, mensajeFatal);
            }
            catch { }

            LiberarSilenciosamente(services, logger, configuration);
            throw;
        }
        catch (Exception ex)
        {
            logger.Fatal(ex, mensajeCritico);
            LiberarSilenciosamente(services, logger, configuration);

            Exception causa = DesempaquetarCausa(ex);
            throw exitCode.HasValue
                ? new FatalBootstrapException(mensajeExcepcion, causa, exitCode: exitCode.Value)
                : new FatalBootstrapException(mensajeExcepcion, causa);
        }
    }

    private static Exception DesempaquetarCausa(Exception ex) =>
        ex is AggregateException agg && agg.InnerExceptions.Count == 1
            ? agg.InnerExceptions[0]
            : ex;

    private static void LiberarSilenciosamente(params object?[] recursos)
    {
        foreach (var recurso in recursos)
        {
            try { (recurso as IDisposable)?.Dispose(); }
            catch { }
        }
    }
}
