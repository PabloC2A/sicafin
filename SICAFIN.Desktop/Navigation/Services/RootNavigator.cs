using Avalonia.Controls;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Desktop.Navigation.Models;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.Shell;
using SICAFIN.Desktop.ViewModels.Seguridad;
using SICAFIN.Desktop.ViewModels.ModuleSelector;
using SICAFIN.Desktop.Views.Seguridad;
using SICAFIN.Desktop.Views.ModuleSelector;

namespace SICAFIN.Desktop.Navigation.Services;

public sealed class RootNavigator(Window window)
{
    public void ShowLogin()
    {
        var sender = App.Servicios.GetRequiredService<ISender>();
        var viewModel = new LoginViewModel(sender);
        viewModel.LoginSucceeded += ShowModuleSelector;
        window.Content = new LoginView { DataContext = viewModel };
    }

    private void ShowModuleSelector(SesionDto sesion)
    {
        var viewModel = new ModuleSelectorViewModel(sesion.Nombres);
        viewModel.ModuleSelected += moduleType => ShowShell(sesion, moduleType);
        viewModel.LogoutRequested += CerrarSesionYMostrarLogin;
        window.Content = new ModuleSelectorView { DataContext = viewModel };
    }

    private void ShowShell(SesionDto sesion, ModuleType moduleType)
    {
        var navigationStore = new NavigationStore();
        var viewModel = new MainShellViewModel(navigationStore, moduleType, sesion.Nombres, sesion.Rol);
        viewModel.NavigateToModulesRequested += () => ShowModuleSelector(sesion);
        viewModel.LogoutRequested += CerrarSesionYMostrarLogin;
        window.Content = new MainShellView { DataContext = viewModel };
    }

    private void CerrarSesionYMostrarLogin()
    {
        App.Servicios.GetService<SesionActual>()?.Cerrar();
        ShowLogin();
    }
}
