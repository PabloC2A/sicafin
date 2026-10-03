using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Threading;
using System.Threading.Tasks;

namespace SICAFIN.Desktop.ViewModels.Configuracion.Productos;

public sealed partial class ProductosViewModel
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HayErrorConsulta))]
    private string? _errorConsulta;

    public bool HayErrorConsulta => !string.IsNullOrWhiteSpace(ErrorConsulta);

    [RelayCommand]
    private Task ActualizarVistaAsync(CancellationToken ct) => InicializarCatalogosProductosAsync(ct);
}
