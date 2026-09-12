using SICAFIN.Desktop.Navigation;

namespace SICAFIN.Desktop.ViewModels.Navigation;

public sealed class SimpleModuleDashboardViewModel(string title, string description) : ViewModelBase
{
    public string Title { get; } = title;
    public string Description { get; } = description;
}
