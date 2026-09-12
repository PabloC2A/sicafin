using System;
using SICAFIN.Desktop.Navigation;
using SICAFIN.Desktop.Navigation.Models;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace SICAFIN.Desktop.ViewModels.ModuleSelector;

public partial class ModuleSelectorViewModel : ViewModelBase
{
    public event Action<ModuleType>? ModuleSelected;

    public event Action? LogoutRequested;

    public ModuleSelectorViewModel(string currentUserName)
    {
        CurrentUserName = currentUserName;
    }

    public string CurrentUserName { get; }

    [RelayCommand]
    private void SelectFinancialModule()
    {
        ModuleSelected?.Invoke(ModuleType.Financiero);
    }

    [RelayCommand]
    private void SelectAccountingModule()
    {
        ModuleSelected?.Invoke(ModuleType.Contable);
    }

    [RelayCommand]
    private void SelectReportingModule()
    {
        ModuleSelected?.Invoke(ModuleType.Reporteria);
    }

    [RelayCommand]
    private void SelectConfigurationModule()
    {
        ModuleSelected?.Invoke(ModuleType.Configuracion);
    }

    [RelayCommand]
    private void Logout()
    {
        LogoutRequested?.Invoke();
    }
}