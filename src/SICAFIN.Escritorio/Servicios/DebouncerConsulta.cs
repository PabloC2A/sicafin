using System.Diagnostics;

namespace SICAFIN.Escritorio.Servicios;

/// <summary>Ejecuta una consulta diferida tras un periodo de inactividad y cancela intentos previos.</summary>
public sealed class DebouncerConsulta : IDisposable
{
    private readonly TimeProvider _reloj;
    private readonly TimeSpan _espera;
    private CancellationTokenSource? _cts;
    private int _version;
    private bool _liberado;

    /// <summary>Inicializa el debouncer con el reloj de la sesión y la espera configurada.</summary>
    public DebouncerConsulta(TimeProvider reloj, TimeSpan? espera = null)
    {
        _reloj = reloj;
        _espera = espera ?? TimeSpan.FromMilliseconds(300);
    }

    /// <summary>Programa la acción y cancela cualquier programación anterior pendiente.</summary>
    public void Programar(Func<Task> accion)
    {
        if (_liberado)
        {
            return;
        }

        Cancelar();
        var version = ++_version;
        var cts = new CancellationTokenSource();
        _cts = cts;
        _ = EsperarAsync(version, cts, accion);
    }

    /// <summary>Cancela la programación pendiente sin liberar el debouncer.</summary>
    public void Cancelar()
    {
        _version++;
        var anterior = _cts;
        _cts = null;
        anterior?.Cancel();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_liberado)
        {
            return;
        }

        _liberado = true;
        Cancelar();
    }

    private async Task EsperarAsync(int version, CancellationTokenSource cts, Func<Task> accion)
    {
        using (cts)
        {
            try
            {
                await Task.Delay(_espera, _reloj, cts.Token);
                if (version != _version || _liberado || cts.IsCancellationRequested)
                {
                    return;
                }

                _cts = null;
                await accion();
            }
            catch (OperationCanceledException)
            {
                // La programación fue reemplazada o cancelada antes de vencer.
            }
            catch (ObjectDisposedException)
            {
                // La pantalla se liberó mientras la espera estaba pendiente.
            }
            catch (Exception error)
            {
                Trace.TraceWarning("No se pudo ejecutar la consulta diferida ({0}).", error.GetType().Name);
            }
        }
    }
}
