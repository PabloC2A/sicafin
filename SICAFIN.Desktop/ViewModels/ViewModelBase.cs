using CommunityToolkit.Mvvm.ComponentModel;
using SICAFIN.Desktop.Navigation;

namespace SICAFIN.Desktop.ViewModels;

/// <summary>
/// Base común de ViewModels de pantalla: centraliza IBusyState (Ocupado/IsBusy/BusyMessage)
/// para que cada pantalla no lo reimplemente por separado.
/// </summary>
public abstract partial class ViewModelBase : SICAFIN.Desktop.Navigation.ViewModelBase, IBusyState
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBusy))]
    private bool _ocupado;

    public bool IsBusy => Ocupado;

    [ObservableProperty]
    private string _busyMessage = string.Empty;
}
