using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio;

public sealed partial class MainWindowViewModel
{
    private int _revisionConexion;
    private long _ultimaRevisionDesconectada = -1;

    /// <summary>Detalle del último intento de reconexión.</summary>
    [ObservableProperty]
    public partial string MensajeConexion { get; private set; } = "No se pudo comunicar con el servidor. Compruebe la conexión de red y vuelva a intentarlo, o cierre la sesión.";

    /// <summary>Bloquea la carcasa mientras la sesión no puede comunicarse con el servidor.</summary>
    [ObservableProperty]
    public partial bool MostrarDialogoConexion { get; private set; }

    partial void OnMostrarDialogoConexionChanged(bool value)
    {
        if (value)
        {
            CerrarAyuda();
        }
    }

    private void AlPerderConexion(long revision, Func<bool> sigueVigente) =>
        EjecutarEnHiloUi(() =>
        {
            if (EstaAutenticado && Volatile.Read(ref _liberado) == 0 && sigueVigente())
            {
                _ultimaRevisionDesconectada = revision;
                MensajeConexion = "No se pudo comunicar con el servidor. Compruebe la conexión de red y vuelva a intentarlo, o cierre la sesión.";
                MostrarDialogoConexion = true;
            }
        });

    [RelayCommand]
    private async Task ReintentarConexionAsync(CancellationToken ct)
    {
        var revision = _revisionConexion;
        if (_canal is null || !EstaAutenticado || !MostrarDialogoConexion)
        {
            return;
        }

        var ultimaDesconexion = _ultimaRevisionDesconectada;
        (EstadoConexionServidor estado, long? revisionConfirmada) resultado;
        try
        {
            resultado = await _canal.SondearConexionServidorAsync(ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return;
        }

        catch (ObjectDisposedException)
        {
            return;
        }

        bool SigueVigente() => EstaAutenticado && !SesionBloqueada && revision == _revisionConexion &&
            Volatile.Read(ref _liberado) == 0 && !ct.IsCancellationRequested;

        if (!SigueVigente())
        {
            return;
        }

        if (resultado.estado != EstadoConexionServidor.Responde)
        {
            if (ultimaDesconexion != _ultimaRevisionDesconectada)
            {
                return;
            }

            MensajeConexion = resultado.estado switch
            {
                EstadoConexionServidor.ErrorTls => "No se pudo establecer una conexión segura con el servidor.",
                EstadoConexionServidor.LimiteSolicitudes => "El servidor está limitando las solicitudes. Intente nuevamente más tarde.",
                EstadoConexionServidor.RespuestaInesperada => "El servidor devolvió una respuesta inesperada.",
                _ => "No se pudo confirmar la respuesta del servidor. Intente nuevamente.",
            };
            return;
        }

        bool ConexionConfirmada() => resultado.revisionConfirmada is long confirmada &&
            _ultimaRevisionDesconectada < confirmada && _canal.EsRevisionConexionActual(confirmada);

        if (!ConexionConfirmada())
        {
            return;
        }

        if (PantallaActiva is PantallaSociosViewModel socios && socios.ActualizarPadronCommand.CanExecute(null))
        {
            await socios.ActualizarPadronCommand.ExecuteAsync(null);
        }

        if (SigueVigente() && ConexionConfirmada())
        {
            MostrarDialogoConexion = false;
        }
    }
}
