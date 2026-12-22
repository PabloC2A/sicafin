using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio;

public sealed partial class MainWindowViewModel
{
    private int _revisionConexion;

    /// <summary>Bloquea la carcasa mientras la sesión no puede comunicarse con el servidor.</summary>
    [ObservableProperty]
    public partial bool MostrarDialogoConexion { get; private set; }

    private void AlPerderConexion(Func<bool> sigueVigente) =>
        EjecutarEnHiloUi(() =>
        {
            if (EstaAutenticado && Volatile.Read(ref _liberado) == 0 && sigueVigente())
            {
                _revisionConexion++;
                MostrarDialogoConexion = true;
            }
        });

    [RelayCommand]
    private async Task ReintentarConexionAsync(CancellationToken ct)
    {
        var revision = _revisionConexion;
        if (_canal is null || !EstaAutenticado || !MostrarDialogoConexion
            || await _canal.VerificarRespuestaServidorAsync(ct) != EstadoConexionServidor.Responde
            || !EstaAutenticado || revision != _revisionConexion || ct.IsCancellationRequested)
        {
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
