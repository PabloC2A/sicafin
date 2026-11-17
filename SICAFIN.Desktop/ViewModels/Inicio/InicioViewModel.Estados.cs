using CommunityToolkit.Mvvm.ComponentModel;
namespace SICAFIN.Desktop.ViewModels.Inicio;
public sealed partial class InicioViewModel
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HayErrorConsulta), nameof(MostrarErrorGeneral))]
    private string? _errorConsulta;
    public bool HayErrorConsulta => !string.IsNullOrWhiteSpace(ErrorConsulta);
}
