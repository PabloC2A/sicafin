using System;
using Microsoft.Extensions.Configuration;
using Serilog;

namespace SICAFIN.Desktop.Bootstrap;

public sealed class BootstrapResult : IDisposable
{
    public IConfigurationRoot Configuration { get; }
    public string EnvironmentName { get; }
    public Serilog.ILogger Logger { get; }
    internal bool Disposed { get; private set; }

    public BootstrapResult(IConfigurationRoot configuration, string environmentName, Serilog.ILogger logger)
    {
        Configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
        EnvironmentName = string.IsNullOrWhiteSpace(environmentName)
            ? throw new ArgumentException("El nombre del entorno no puede ser nulo ni vacío.", nameof(environmentName))
            : environmentName;
        Logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public void Dispose()
    {
        if (Disposed)
        {
            return;
        }

        // Orden de disposición estrictamente inverso a la adquisición:
        // 1. Logger (flush determinista de buffers y cierre de archivo de log).
        (Logger as IDisposable)?.Dispose();

        // 2. Configuration (liberación de proveedores).
        (Configuration as IDisposable)?.Dispose();

        Disposed = true;
    }
}
