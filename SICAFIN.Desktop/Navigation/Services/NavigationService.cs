using System;
using SICAFIN.Desktop.Navigation;

namespace SICAFIN.Desktop.Navigation.Services;

public sealed class NavigationService
{
    private readonly NavigationStore navigationStore;
    private readonly Func<ViewModelBase> createViewModel;

    public NavigationService(NavigationStore navigationStore, Func<ViewModelBase> createViewModel)
    {
        this.navigationStore = navigationStore;
        this.createViewModel = createViewModel;
    }

    public void Navigate()
    {
        navigationStore.SetCurrentViewModel(createViewModel());
    }
}