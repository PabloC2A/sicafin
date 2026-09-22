using System;
using Microsoft.Extensions.Configuration;
using Serilog;

namespace SICAFIN.Desktop.Bootstrap;

public sealed class BootstrapResult : IDisposable
{
    public IConfigurationRoot Configuration { get; }
    public string EnvironmentName { get; }
    public Serilog.ILogger Logger { get; }
    public IServiceProvider Services { get; }
    public bool DatabaseReady { get; }
    public bool IdentityReady { get; }
    internal bool Disposed { get; private set; }

    public BootstrapResult(
        IConfigurationRoot configuration,
        string environmentName,
        Serilog.ILogger logger,
        IServiceProvider services,
        bool databaseReady = false,
        bool identityReady = false)
    {
        Configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
        EnvironmentName = string.IsNullOrWhiteSpace(environmentName)
            ? throw new ArgumentException("El nombre del entorno no puede ser nulo ni vacío.", nameof(environmentName))
            : environmentName;
        Logger = logger ?? throw new ArgumentNullException(nameof(logger));
        Services = services ?? throw new ArgumentNullException(nameof(services));
        DatabaseReady = databaseReady;
        IdentityReady = identityReady;
    }

    public void Dispose()
    {
        if (Disposed)
        {
            return;
        }

        Disposed = true; // Marca inmediata: el intento de liberación queda marcado como iniciado e idempotente

        Exception? primeraExcepcion = null;

        // 1. Contenedor de servicios: libera los servicios desechables que el contenedor raíz posee,
        //    manteniendo disponible el logger mientras se liberan los servicios del contenedor.
        try
        {
            (Services as IDisposable)?.Dispose();
        }
        catch (Exception ex)
        {
            primeraExcepcion = ex;
        }

        // 2. Logger: flush determinista de buffers y cierre seguro de descriptores de archivo.
        try
        {
            (Logger as IDisposable)?.Dispose();
        }
        catch (Exception ex)
        {
            primeraExcepcion ??= ex;
        }

        // 3. Configuration: liberación de proveedores de configuración.
        try
        {
            (Configuration as IDisposable)?.Dispose();
        }
        catch (Exception ex)
        {
            primeraExcepcion ??= ex;
        }

        if (primeraExcepcion is not null)
        {
            throw primeraExcepcion;
        }
    }
}
