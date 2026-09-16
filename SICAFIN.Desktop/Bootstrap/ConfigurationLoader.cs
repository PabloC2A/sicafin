using System;
using Microsoft.Extensions.Configuration;

namespace SICAFIN.Desktop.Bootstrap;

internal static class ConfigurationLoader
{
    internal static IConfigurationRoot Cargar(string environmentName, string[] args, string basePath)
    {
        if (string.IsNullOrWhiteSpace(environmentName))
        {
            throw new ArgumentException("El nombre del entorno no puede ser nulo ni vacío.", nameof(environmentName));
        }

        if (args is null)
        {
            throw new ArgumentNullException(nameof(args));
        }

        if (string.IsNullOrWhiteSpace(basePath))
        {
            throw new ArgumentException("La ruta base no puede ser nula ni vacía.", nameof(basePath));
        }

        try
        {
            return new ConfigurationBuilder()
                .SetBasePath(basePath)
                .AddJsonFile("appsettings.json", optional: true, reloadOnChange: false)
                .AddJsonFile($"appsettings.{environmentName}.json", optional: true, reloadOnChange: false)
                .AddEnvironmentVariables(prefix: "SICAFIN_")
                .AddCommandLine(args)
                .Build();
        }
        catch (Exception ex)
        {
            throw new FatalBootstrapException("Error crítico al cargar la configuración.", ex);
        }
    }
}
