using System.Diagnostics;

namespace SICAFIN.Escritorio.Servicios;

/// <summary>Ejecuta una consulta diferida tras un periodo de inactividad y cancela intentos previos.</summary>
public sealed class DebouncerConsulta : IDisposable
{
    private readonly TimeProvider _reloj;
    private readonly TimeSpan _espera;
    private readonly Lock _lock = new();
    private CancellationTokenSource? _cts;
    private int _version;
    private bool _liberado;

    /// <summary>Inicializa el debouncer con el reloj de la sesión y la espera configurada.</summary>
    public DebouncerConsulta(TimeProvider reloj, TimeSpan? espera = null)
    {
        ArgumentNullException.ThrowIfNull(reloj);
        _reloj = reloj;
        _espera = espera ?? TimeSpan.FromMilliseconds(300);
        ArgumentOutOfRangeException.ThrowIfNegative(_espera.Ticks, nameof(espera));
    }

    /// <summary>Programa la acción y cancela cualquier programación anterior pendiente.</summary>
    public void Programar(Func<Task> accion)
    {
        ArgumentNullException.ThrowIfNull(accion);
        CancellationTokenSource? anterior;
        CancellationTokenSource cts;
        CancellationToken token;
        int version;
        lock (_lock)
        {
            if (_liberado)
            {
                return;
            }

            anterior = _cts;
            cts = new CancellationTokenSource();
            token = cts.Token;
            _cts = cts;
            version = ++_version;
        }

        CancelarYLiberar(anterior);
        _ = EsperarAsync(version, cts, accion, token);
    }

    /// <summary>Cancela la programación pendiente sin liberar el debouncer.</summary>
    public void Cancelar()
    {
        CancellationTokenSource? anterior;
        lock (_lock)
        {
            anterior = _cts;
            _cts = null;
            _version++;
        }

        CancelarYLiberar(anterior);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        CancellationTokenSource? anterior;
        lock (_lock)
        {
            if (_liberado)
            {
                return;
            }

            _liberado = true;
            anterior = _cts;
            _cts = null;
            _version++;
        }

        CancelarYLiberar(anterior);
    }

    private async Task EsperarAsync(int version, CancellationTokenSource cts, Func<Task> accion, CancellationToken cancellationToken)
    {
        var liberar = false;
        try
        {
            await Task.Delay(_espera, _reloj, cancellationToken);
            lock (_lock)
            {
                if (version != _version || _liberado || !ReferenceEquals(_cts, cts))
                {
                    return;
                }

                // Quien retira la fuente es su único dueño. La acción ya no está pendiente.
                _cts = null;
                liberar = true;
            }

            await accion();
        }
        catch (OperationCanceledException)
        {
            // La programación o la consulta fue cancelada.
        }
        catch (ObjectDisposedException) when (cancellationToken.IsCancellationRequested)
        {
            // Se canceló la fuente mientras se registraba la espera.
        }
        catch (Exception error)
        {
            Trace.TraceWarning("No se pudo ejecutar la consulta diferida ({0}).", error.GetType().Name);
        }
        finally
        {
            lock (_lock)
            {
                if (ReferenceEquals(_cts, cts))
                {
                    _cts = null;
                    liberar = true;
                }
            }

            if (liberar)
            {
                cts.Dispose();
            }
        }
    }

    private static void CancelarYLiberar(CancellationTokenSource? anterior)
    {
        if (anterior is null)
        {
            return;
        }

        try
        {
            anterior.Cancel();
        }
        finally
        {
            anterior.Dispose();
        }
    }
}
