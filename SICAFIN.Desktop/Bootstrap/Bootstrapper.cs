using System;
using Microsoft.Extensions.Configuration;

namespace SICAFIN.Desktop.Bootstrap;

public static class Bootstrapper
{
    public static BootstrapResult Iniciar(string[] args)
    {
        string environment = EnvironmentDetector.Detectar(args);
        IConfigurationRoot configuration = ConfigurationLoader.Cargar(environment, args, AppContext.BaseDirectory);
        return new BootstrapResult(configuration, environment);
    }
}
