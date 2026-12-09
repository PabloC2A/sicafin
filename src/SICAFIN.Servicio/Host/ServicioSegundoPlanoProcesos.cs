using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;

namespace SICAFIN.Servicio.Host;

/// <summary>
/// Puerto de orquestación del ciclo diario de procesos programados invocado por
/// <see cref="ServicioSegundoPlanoProcesos"/> bajo identidad de <c>sistema</c>.
/// </summary>
public interface IOrquestadorCicloProcesosProgramados
{
    /// <summary>Ejecuta los procesos programados pendientes para la fecha operativa indicada.</summary>
    Task EjecutarCicloAsync(DateOnly fechaOperativa, CancellationToken ct = default);
}

/// <summary>
/// Servicio en segundo plano que dispara periódicamente la evaluación de procesos programados
/// bajo el ámbito de <c>sistema</c>, respetando <c>ApplicationStopping</c> y las garantías
/// de idempotencia del planificador (DEC-43).
/// </summary>
public sealed partial class ServicioSegundoPlanoProcesos : BackgroundService
{
    private readonly IServiceScopeFactory _alcances;
    private readonly TimeProvider _reloj;
    private readonly ILogger<ServicioSegundoPlanoProcesos> _logger;
    private readonly TimeSpan _intervalo;

    /// <summary>Inicializa el servicio en segundo plano de procesos programados.</summary>
    public ServicioSegundoPlanoProcesos(
        IServiceScopeFactory alcances,
        TimeProvider reloj,
        ILogger<ServicioSegundoPlanoProcesos> logger,
        TimeSpan? intervalo = null)
    {
        ArgumentNullException.ThrowIfNull(alcances);
        ArgumentNullException.ThrowIfNull(reloj);
        ArgumentNullException.ThrowIfNull(logger);

        _alcances = alcances;
        _reloj = reloj;
        _logger = logger;
        _intervalo = intervalo is { Ticks: > 0 } valor ? valor : TimeSpan.FromMinutes(15);
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var temporizador = new PeriodicTimer(_intervalo, _reloj);
        while (!stoppingToken.IsCancellationRequested)
        {
            await EjecutarCicloSeguroAsync(stoppingToken).ConfigureAwait(false);
            try
            {
                if (!await temporizador.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
                {
                    break;
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }

    internal async Task EjecutarCicloSeguroAsync(CancellationToken ct)
    {
        try
        {
            await using var alcance = _alcances.CreateAsyncScope();
            var orquestador = alcance.ServiceProvider.GetService<IOrquestadorCicloProcesosProgramados>();
            var sesion = alcance.ServiceProvider.GetService<ISesion>();
            if (orquestador is null || sesion is null)
            {
                return;
            }

            DateOnly fechaOperativa;
            var uow = alcance.ServiceProvider.GetService<IUnidadDeTrabajo>();
            var asientos = alcance.ServiceProvider.GetService<IAsientoContableRepositorio>();
            if (uow is not null && asientos is not null)
            {
                DateOnly? fechaAbierta;
                using (sesion.AmbitoSistema())
                {
                    await using var tx = await uow.Iniciar(ct).ConfigureAwait(false);
                    fechaAbierta = await asientos.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
                    await tx.Deshacer(ct).ConfigureAwait(false);
                }

                if (fechaAbierta is not { } abierta)
                {
                    return;
                }

                fechaOperativa = abierta;
            }
            else
            {
                fechaOperativa = RelojNegocio.FechaActual(_reloj);
            }

            using (sesion.AmbitoSistema())
            {
                await orquestador.EjecutarCicloAsync(fechaOperativa, ct).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Apagado ordenado del host.
        }
        catch (Exception ex)
        {
            LogErrorCicloProcesos(_logger, ex.GetType().Name);
        }
    }

    [LoggerMessage(
        EventId = 6010,
        Level = LogLevel.Error,
        Message = "Error controlado durante el ciclo de procesos programados en segundo plano ({TipoExcepcion}).")]
    private static partial void LogErrorCicloProcesos(ILogger logger, string tipoExcepcion);
}
