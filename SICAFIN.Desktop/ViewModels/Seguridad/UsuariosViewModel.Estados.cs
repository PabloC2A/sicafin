using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Threading;
using System.Threading.Tasks;

namespace SICAFIN.Desktop.ViewModels.Seguridad;

public sealed partial class UsuariosViewModel
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HayErrorConsulta))]
    [NotifyPropertyChangedFor(nameof(PuedeAsignarRol))]
    private string? _errorConsulta;

    public bool HayErrorConsulta => !string.IsNullOrWhiteSpace(ErrorConsulta);

    [RelayCommand]
    private Task ActualizarVistaAsync(CancellationToken ct) => CargarAsync(ct);
}
