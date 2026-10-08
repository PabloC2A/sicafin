using CommunityToolkit.Mvvm.Input;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Dialogs;

public sealed class AppearanceDialogViewModel : ViewModelBase
{
    private readonly IAppearanceService appearance;
    private string saveWarning = string.Empty;
    public AppearanceDialogViewModel(NavigationStore navigation, IAppearanceService appearance)
    {
        this.appearance = appearance;
        CloseCommand = new RelayCommand(navigation.CloseModal);
    }

    public bool IsLight { get => appearance.Mode == AppearanceMode.Light; set { if (value) Select(AppearanceMode.Light); } }
    public bool IsDark { get => appearance.Mode == AppearanceMode.Dark; set { if (value) Select(AppearanceMode.Dark); } }
    public bool IsSystem { get => appearance.Mode == AppearanceMode.System; set { if (value) Select(AppearanceMode.System); } }
    public string SaveWarning => saveWarning;
    public bool HasSaveWarning => saveWarning.Length > 0;
    public IRelayCommand CloseCommand { get; }

    private void Select(AppearanceMode mode)
    {
        if (appearance.Mode == mode) return;
        saveWarning = appearance.SetMode(mode) ?? string.Empty;
        OnPropertyChanged(nameof(IsLight));
        OnPropertyChanged(nameof(IsDark));
        OnPropertyChanged(nameof(IsSystem));
        OnPropertyChanged(nameof(SaveWarning));
        OnPropertyChanged(nameof(HasSaveWarning));
    }
}
