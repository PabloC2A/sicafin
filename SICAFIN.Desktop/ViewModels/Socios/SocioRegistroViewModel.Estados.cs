using CommunityToolkit.Mvvm.ComponentModel;
namespace SICAFIN.Desktop.ViewModels.Socios;
public sealed partial class SocioRegistroViewModel
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HayErrorConsulta))]
    private string? _errorConsulta;
    public bool HayErrorConsulta => !string.IsNullOrWhiteSpace(ErrorConsulta);
}
