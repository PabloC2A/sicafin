using Avalonia.Controls;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.Shell;
using SICAFIN.Desktop.ViewModels.Seguridad;
using SICAFIN.Desktop.Views.Seguridad;

namespace SICAFIN.Desktop.Navigation.Services;

public sealed class RootNavigator(Window window)
{
    public void ShowLogin()
    {
        var sender = App.Servicios.GetRequiredService<ISender>();
        var viewModel = new LoginViewModel(sender);
        viewModel.LoginSucceeded += ShowShell;
        window.Content = new LoginView { DataContext = viewModel };
    }

    private void ShowShell(SesionDto sesion)
    {
        var navigationStore = new NavigationStore();
        var viewModel = new MainShellViewModel(navigationStore, sesion.Nombres, sesion.Rol);
        viewModel.LogoutRequested += CerrarSesionYMostrarLogin;
        window.Content = new MainShellView { DataContext = viewModel };
    }

    private void CerrarSesionYMostrarLogin()
    {
        App.Servicios.GetService<SesionActual>()?.Cerrar();
        ShowLogin();
    }
}
