using System;
using Microsoft.Extensions.Configuration;

namespace SICAFIN.Desktop.Bootstrap;

public sealed class BootstrapResult : IDisposable
{
    public IConfigurationRoot Configuration { get; }
    public string EnvironmentName { get; }
    internal bool Disposed { get; private set; }

    public BootstrapResult(IConfigurationRoot configuration, string environmentName)
    {
        Configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
        EnvironmentName = string.IsNullOrWhiteSpace(environmentName)
            ? throw new ArgumentException("El nombre del entorno no puede ser nulo ni vacío.", nameof(environmentName))
            : environmentName;
    }

    public void Dispose()
    {
        if (Disposed)
        {
            return;
        }

        // La interfaz IConfigurationRoot no extiende IDisposable en este paquete;
        // la raíz concreta sí lo implementa, por eso la liberación va por cast.
        (Configuration as IDisposable)?.Dispose();
        Disposed = true;
    }
}
