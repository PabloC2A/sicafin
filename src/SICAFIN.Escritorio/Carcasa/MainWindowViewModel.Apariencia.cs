using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace SICAFIN.Escritorio;

public sealed partial class MainWindowViewModel
{
    /// <summary>Modelo de vista del selector modal de apariencia local.</summary>
    public DialogoAparienciaViewModel AparienciaModal { get; }

    /// <summary>Indica si el modal de apariencia se muestra sobre la ventana principal.</summary>
    [ObservableProperty]
    public partial bool MostrarModalApariencia { get; private set; }

    /// <summary>Abre el selector de tema claro, oscuro o del sistema.</summary>
    [RelayCommand]
    private void AbrirApariencia()
    {
        if (!EstaAutenticado || SesionBloqueada)
        {
            return;
        }

        AparienciaModal.Sincronizar();
        MostrarModalApariencia = true;
    }

    /// <summary>Cierra el selector de apariencia.</summary>
    [RelayCommand]
    private void CerrarApariencia() => MostrarModalApariencia = false;
}
