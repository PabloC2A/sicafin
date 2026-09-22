using System;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Serilog;
using SICAFIN.Desktop.Services;
using SICAFIN.Infrastructure;

namespace SICAFIN.Desktop.Bootstrap;

internal static class DependencyInjectionConfigurator
{
    internal static IServiceProvider Configurar(
        IConfigurationRoot configuration,
        string environmentName,
        string[] args,
        Serilog.ILogger logger,
        Action<IServiceCollection>? configureServicesOverride = null,
        string? rutaDbOverride = null,
        string? claveDbOverride = null)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environmentName);
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(logger);

        // 1. Resolución segura de persistencia y secretos (F5 resuelve y registra; F6 abre y verifica)
        string connectionString = DatabaseSecretResolver.ResolverCadenaConexion(
            configuration,
            environmentName,
            args,
            rutaDbOverride,
            claveDbOverride);

        string rutaDb = new SqliteConnectionStringBuilder(connectionString).DataSource;

        // 2. Inicialización obligatoria del bundle SQLitePCLRaw SQLCipher
        SQLitePCL.Batteries_V2.Init();

        var services = new ServiceCollection();

        // 3. Infraestructura Transversal / Fundacional
        services.AddSingleton<IConfiguration>(configuration);
        services.AddSingleton<IConfigurationRoot>(configuration);

        // Puente hacia Microsoft.Extensions.Logging sin registrar Serilog.ILogger en DI (Opción G)
        services.AddLogging(builder => builder.AddSerilog(logger, dispose: false));

        // 4. Registro del Grafo de Infraestructura de Persistencia y Dominio
        services.AgregarInfraestructura(connectionString);
        services.AddScoped<DatabaseReadinessInitializer>();
        services.AddScoped<IdentityProvisioningInitializer>();

        logger.Information("Infraestructura de persistencia configurada en {DatabasePath}", rutaDb);

        // 5. Servicios Productivos de Presentación/Sesión Permitidos en F4
        services.AddSingleton<SesionActual>();

        // 6. Seam de pruebas: después de registrar dependencias base y antes de BuildServiceProvider
        configureServicesOverride?.Invoke(services);

        var options = new ServiceProviderOptions
        {
            ValidateScopes = true,
            ValidateOnBuild = true
        };

        // Compilación con validación temprana del grafo registrable y detección de captive dependencies
        return services.BuildServiceProvider(options);
    }
}
