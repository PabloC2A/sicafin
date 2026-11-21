using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using SICAFIN.Desktop.Presentation.Messages;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Desktop.Services;

/// <summary>Coordina procesos locales sin compartir contextos entre ejecuciones.</summary>
public sealed class PlanificadorProcesos(
    IProcesosProgramados procesos,
    SesionActual session,
    ILogger<PlanificadorProcesos> logger,
    string database) : IDisposable
{
    private readonly CancellationTokenSource _vida = new();
    private readonly object _cicloLock = new();
    private PeriodicTimer? _timer;
    private CancellationTokenSource? _stop;
    private Task? _bucle;
    private int _revisando;
    private bool _disposed;

    private static readonly Action<ILogger, Exception?> ReviewFailed = LoggerMessage.Define(
        LogLevel.Error, new EventId(4100, "Planificador"), "Falló la revisión del planificador local.");
    private static readonly Action<ILogger, string, Exception?> InvalidCron = LoggerMessage.Define<string>(
        LogLevel.Warning, new EventId(4101, "Cron"), "CRON inválido en {Proceso}.");
    private static readonly Action<ILogger, string, string, Exception?> JobFailed = LoggerMessage.Define<string, string>(
        LogLevel.Warning, new EventId(4102, "Proceso"), "Proceso programado {Proceso} falló: {Errores}");

    public void Iniciar()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        Detener();
        var stop = new CancellationTokenSource();
        var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        var token = stop.Token;
        lock (_cicloLock)
        {
            if (_disposed)
            {
                timer.Dispose();
                stop.Dispose();
                return;
            }
            _stop = stop;
            _timer = timer;
            _bucle = EjecutarBucleAsync(timer, token);
        }
    }

    public void Detener()
    {
        CancellationTokenSource? stop;
        PeriodicTimer? timer;
        Task? bucle;
        lock (_cicloLock)
        {
            stop = _stop;
            timer = _timer;
            bucle = _bucle;
            _stop = null;
            _timer = null;
            _bucle = null;
        }

        stop?.Cancel();
        timer?.Dispose();
        if (stop is not null)
        {
            if (bucle is null)
                stop.Dispose();
            else
                _ = bucle.ContinueWith(
                    static (_, estado) => ((CancellationTokenSource)estado!).Dispose(),
                    stop,
                    CancellationToken.None,
                    TaskContinuationOptions.ExecuteSynchronously,
                    TaskScheduler.Default);
        }
    }

    private async Task EjecutarBucleAsync(PeriodicTimer timer, CancellationToken token)
    {
        try
        {
            while (await timer.WaitForNextTickAsync(token).ConfigureAwait(false))
            {
                if (token.IsCancellationRequested || !PuedeEjecutar) continue;
                try
                {
                    await RevisarAsync(DateTimeOffset.Now, token).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                    break;
                }
                catch (ObjectDisposedException) when (token.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    ReviewFailed(logger, ex);
                }
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (ObjectDisposedException) { }
        finally
        {
            timer.Dispose();
        }
    }

    private bool PuedeEjecutar => session.Autenticado && session.Tiene(Permisos.ContabilidadRegistrar);

    /// <summary>Una sola revisión vigente, tanto desde el temporizador como desde otros consumidores.</summary>
    public async Task RevisarAsync(DateTimeOffset now, CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!PuedeEjecutar || Interlocked.CompareExchange(ref _revisando, 1, 0) != 0) return;

        try
        {
            using var ligada = CancellationTokenSource.CreateLinkedTokenSource(ct, _vida.Token);
            await RevisarCoreAsync(now, ligada.Token);
        }
        finally
        {
            Volatile.Write(ref _revisando, 0);
        }
    }

    private async Task RevisarCoreAsync(DateTimeOffset now, CancellationToken ct)
    {
        var sesion = new SesionDeOperacion(session, ct);
        var actor = sesion.UsuarioId;
        ct.ThrowIfCancellationRequested();
        var list = await procesos.ListarActivosAsync(ct);
        ct.ThrowIfCancellationRequested();
        if (!list.EsExitoso) return;

        foreach (var process in list.Valor.OrderBy(p => p.Nombre, StringComparer.Ordinal))
        {
            ct.ThrowIfCancellationRequested();
            if (!sesion.SigueVigente(Permisos.ContabilidadRegistrar)) return;
            if (process.Nombre is not ("MORA-DIARIA" or "INTERES-AHORRO-MENSUAL" or "PROVISION-MENSUAL" or "CIERRE-DIARIO" or "BALANCE-DIARIO")) continue;

            ExpresionCron cron;
            try
            {
                cron = new ExpresionCron(process.ExpresionCron);
            }
            catch (FormatException ex)
            {
                InvalidCron(logger, process.Nombre, ex);
                continue;
            }

            if (process.ProximaEjecucion is { } earliest && now.LocalDateTime < earliest) continue;
            if (!cron.Coincide(now.LocalDateTime)) continue;

            var folder = Path.Combine(Path.GetDirectoryName(database)!,
                "programacion-" + Path.GetFileNameWithoutExtension(database), process.Id.ToString("N"));
            Directory.CreateDirectory(folder);
            FileStream executionLock;
            try
            {
                executionLock = new FileStream(Path.Combine(folder, "ejecutor.lock"),
                    FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException)
            {
                continue;
            }

            using (executionLock)
            {
                var slot = now.UtcDateTime.ToString(cron.ConSegundos ? "yyyyMMddHHmmss" : "yyyyMMddHHmm", CultureInfo.InvariantCulture);
                var record = Path.Combine(folder, slot + ".json");
                if (File.Exists(record)) continue;
                await PublicarRegistroAsync(record, new { Estado = "Iniciada", Usuario = actor, Momento = now }, false, ct);

                SICAFIN.Domain.Common.Resultado<bool> result;
                try
                {
                    result = await procesos.EjecutarAsync(process.Id, actor, ct);
                }
                catch (Exception ex)
                {
                    await PublicarRegistroAsync(record, new
                    {
                        Estado = "Interrumpida", Usuario = actor, Momento = now, Error = ex.Message
                    }, true, CancellationToken.None);
                    throw;
                }
                await PublicarRegistroAsync(record, new
                {
                    Estado = result.EsExitoso ? "Correcta" : "Fallida",
                    Usuario = actor,
                    Momento = now,
                    Errores = result.Errores.Select(e => e.Mensaje).ToArray()
                }, true, CancellationToken.None);
                if (!result.EsExitoso) JobFailed(logger, process.Nombre, MensajesError.Unir(result.Errores), null);
            }
        }
    }

    private static async Task PublicarRegistroAsync<T>(string record, T contenido, bool reemplazar, CancellationToken ct)
    {
        var provisional = record + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var archivo = new FileStream(provisional, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                await JsonSerializer.SerializeAsync(archivo, contenido, cancellationToken: ct);
                await archivo.FlushAsync(ct);
            }
            ct.ThrowIfCancellationRequested();
            File.Move(provisional, record, reemplazar);
        }
        finally
        {
            if (File.Exists(provisional)) File.Delete(provisional);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _vida.Cancel();
        Detener();
        _vida.Dispose();
    }
}
