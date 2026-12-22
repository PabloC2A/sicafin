using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio;

public sealed partial class MainWindowViewModel
{
    private int _revisionConexion;

    /// <summary>Detalle del último intento de reconexión.</summary>
    [ObservableProperty]
    public partial string MensajeConexion { get; private set; } = "No se pudo comunicar con el servidor. Compruebe la conexión de red y vuelva a intentarlo, o cierre la sesión.";

    /// <summary>Bloquea la carcasa mientras la sesión no puede comunicarse con el servidor.</summary>
    [ObservableProperty]
    public partial bool MostrarDialogoConexion { get; private set; }

    private void AlPerderConexion(Func<bool> sigueVigente) =>
        EjecutarEnHiloUi(() =>
        {
            if (EstaAutenticado && Volatile.Read(ref _liberado) == 0 && sigueVigente())
            {
                _revisionConexion++;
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

        EstadoConexionServidor estado;
        try
        {
            estado = await _canal.VerificarRespuestaServidorAsync(ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return;
        }

        if (!EstaAutenticado || revision != _revisionConexion || ct.IsCancellationRequested)
        {
            return;
        }

        if (estado != EstadoConexionServidor.Responde)
        {
            MensajeConexion = estado switch
            {
                EstadoConexionServidor.ErrorTls => "No se pudo establecer una conexión segura con el servidor.",
                EstadoConexionServidor.LimiteSolicitudes => "El servidor está limitando las solicitudes. Intente nuevamente más tarde.",
                EstadoConexionServidor.RespuestaInesperada => "El servidor devolvió una respuesta inesperada.",
                _ => "No se pudo confirmar la respuesta del servidor. Intente nuevamente.",
            };
            return;
        }

        if (PantallaActiva is PantallaSociosViewModel socios && socios.ActualizarPadronCommand.CanExecute(null))
        {
            await socios.ActualizarPadronCommand.ExecuteAsync(null);
        }

        if (EstaAutenticado && revision == _revisionConexion && !ct.IsCancellationRequested)
        {
            MostrarDialogoConexion = false;
        }
    }
}
