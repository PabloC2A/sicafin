using System;
using System.IO;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Desktop.Services;

/// <summary>Planificador local: sesión autorizada, scopes aislados y reclamación durable por ocurrencia.</summary>
public sealed class PlanificadorProcesos(IServiceScopeFactory scopes, SesionActual session, ILogger<PlanificadorProcesos> logger, string database)
    : IDisposable
{
    private DispatcherTimer? _timer;
    private CancellationTokenSource? _stop;
    private bool _busy;
    private static readonly Action<ILogger, Exception?> ReviewFailed = LoggerMessage.Define(LogLevel.Error, new EventId(4100, "Planificador"), "Falló la revisión del planificador local.");
    private static readonly Action<ILogger, string, Exception?> InvalidCron = LoggerMessage.Define<string>(LogLevel.Warning, new EventId(4101, "Cron"), "CRON inválido en {Proceso}.");
    private static readonly Action<ILogger, string, string, Exception?> JobFailed = LoggerMessage.Define<string, string>(LogLevel.Warning, new EventId(4102, "Proceso"), "Proceso programado {Proceso} falló: {Errores}");
    public void Iniciar()
    {
        Detener(); _stop = new CancellationTokenSource();
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += OnTick; _timer.Start();
    }
    public void Detener() { _timer?.Stop(); if (_timer is not null) _timer.Tick -= OnTick; _timer = null; _stop?.Cancel(); }
    private async void OnTick(object? sender, EventArgs e)
    {
        if (_busy || _stop is null || !session.Autenticado || !session.Tiene(Permisos.ContabilidadRegistrar)) return;
        _busy = true;
        try { await RevisarAsync(DateTimeOffset.Now, _stop.Token); }
        catch (OperationCanceledException) { }
        catch (Exception ex) { ReviewFailed(logger, ex); }
        finally { _busy = false; }
    }
    public async Task RevisarAsync(DateTimeOffset now, CancellationToken ct = default)
    {
        if (!session.Autenticado || !session.Tiene(Permisos.ContabilidadRegistrar)) return;
        var actor = session.UsuarioId;
        using var scope = scopes.CreateScope(); var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
        var list = await mediator.Send(new ListarProcesosProgramados(true), ct);
        if (!list.EsExitoso) return;
        foreach (var process in list.Valor.OrderBy(p => p.Nombre, StringComparer.Ordinal))
        {
            if (process.Nombre is not ("MORA-DIARIA" or "INTERES-AHORRO-MENSUAL" or "PROVISION-MENSUAL" or "CIERRE-DIARIO" or "BALANCE-DIARIO")) continue;
            ct.ThrowIfCancellationRequested(); if (actor != session.UsuarioId || !session.Autenticado) return;
            ExpresionCron cron;
            try { cron = new ExpresionCron(process.ExpresionCron); }
            catch (FormatException ex) { InvalidCron(logger, process.Nombre, ex); continue; }
            if (process.ProximaEjecucion is { } earliest && now.LocalDateTime < earliest) continue;
            if (!cron.Coincide(now.LocalDateTime)) continue;
            var folder = Path.Combine(Path.GetDirectoryName(database)!, "programacion-" + Path.GetFileNameWithoutExtension(database), process.Id.ToString("N"));
            Directory.CreateDirectory(folder);
            FileStream executionLock;
            try { executionLock = new FileStream(Path.Combine(folder, "ejecutor.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
            catch (IOException) { continue; }
            using (executionLock)
            {
                var slot = now.UtcDateTime.ToString(cron.ConSegundos ? "yyyyMMddHHmmss" : "yyyyMMddHHmm", CultureInfo.InvariantCulture);
                var record = Path.Combine(folder, slot + ".json");
                if (File.Exists(record)) continue;
                using (var claim = new FileStream(record, FileMode.CreateNew, FileAccess.Write, FileShare.Read))
                { JsonSerializer.Serialize(claim, new { Estado = "Iniciada", Usuario = actor, Momento = now }); claim.Flush(true); }
                try
                {
                    // Every occurrence gets its own context; a previous failed command cannot leak tracked entities.
                    using var jobScope = scopes.CreateScope();
                    var result = await jobScope.ServiceProvider.GetRequiredService<IMediator>().Send(new EjecutarProcesoProgramado(process.Id, actor), ct);
                    File.WriteAllText(record, JsonSerializer.Serialize(new { Estado = result.EsExitoso ? "Correcta" : "Fallida", Usuario = actor, Momento = now, Errores = result.Errores.Select(e => e.Mensaje).ToArray() }));
                    if (!result.EsExitoso) JobFailed(logger, process.Nombre, string.Join(" ", result.Errores.Select(e => e.Mensaje)), null);
                }
                catch (Exception ex)
                {
                    File.WriteAllText(record, JsonSerializer.Serialize(new { Estado = "Interrumpida", Usuario = actor, Momento = now, Error = ex.Message }));
                    throw;
                }
            }
        }
    }
    public void Dispose() { Detener(); _stop?.Dispose(); }
}
