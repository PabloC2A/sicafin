using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using SICAFIN.Escritorio.Controles.Formularios;

namespace SICAFIN.Escritorio.Controles.Dialogos;

/// <summary>Superficie opaca para recuperar o cerrar la sesión bloqueada.</summary>
public sealed partial class CapaBloqueoSesion : UserControl
{
    public CapaBloqueoSesion() => InitializeComponent();

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsVisibleProperty && IsVisible)
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (IsVisible)
                {
                    this.FindControl<CampoContrasenia>("EntradaClave")?.EnfocarEntrada();
                }
            });
        }
    }
}
