using System;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Serilog;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.Bootstrap;

internal static class DependencyInjectionConfigurator
{
    internal static IServiceProvider Configurar(
        IConfigurationRoot configuration,
        Serilog.ILogger logger,
        Action<IServiceCollection>? configureServicesOverride = null)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(logger);

        var services = new ServiceCollection();

        // 1. Infraestructura Transversal / Fundacional
        services.AddSingleton<IConfiguration>(configuration);
        services.AddSingleton<IConfigurationRoot>(configuration);

        // Puente hacia Microsoft.Extensions.Logging sin registrar Serilog.ILogger en DI (Opción G)
        services.AddLogging(builder => builder.AddSerilog(logger, dispose: false));

        // 2. Servicios Productivos Permitidos en F4
        services.AddSingleton<SesionActual>();

        // 3. Seam de pruebas: después de dependencias base de F4 y antes de BuildServiceProvider
        configureServicesOverride?.Invoke(services);

        var options = new ServiceProviderOptions
        {
            ValidateScopes = true,
            ValidateOnBuild = true
        };

        // Propaga directamente cualquier excepción ocurrida durante la construcción o validación
        return services.BuildServiceProvider(options);
    }
}
