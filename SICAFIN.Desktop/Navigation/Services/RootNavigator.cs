using System;
using Avalonia.Controls;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.Shell;
using SICAFIN.Desktop.ViewModels.Seguridad;
using SICAFIN.Desktop.Views.Seguridad;

namespace SICAFIN.Desktop.Navigation.Services;

/// <summary>
/// Dueño de la navegación de sesión y de los scopes LoginScope/SessionScope.
/// NO es dueño de BootstrapResult (lo es Program). Idempotente al dispose.
/// </summary>
public sealed class RootNavigator : IDisposable
{
    private readonly Window window;
    private readonly IServiceProvider rootServices;
    private IServiceScope? loginScope;
    private IServiceScope? sessionScope;
    private LoginViewModel? loginViewModel;
    private MainShellViewModel? mainShell;
    private bool disposed;

    public RootNavigator(Window window, IServiceProvider rootServices)
    {
        this.window = window ?? throw new ArgumentNullException(nameof(window));
        this.rootServices = rootServices ?? throw new ArgumentNullException(nameof(rootServices));
    }

    public void ShowLogin() => MostrarLogin();

    private void MostrarLogin(string? aviso = null)
    {
        ObjectDisposedException.ThrowIf(disposed, this);

        DisposeSession();

        loginScope = rootServices.CreateScope();
        loginViewModel = loginScope.ServiceProvider.GetRequiredService<LoginViewModel>();
        loginViewModel.AvisoSesion = aviso ?? string.Empty;
        loginViewModel.LoginSucceeded += OnLoginSucceeded;
        window.Content = new LoginView { DataContext = loginViewModel };
    }

    private void OnLoginSucceeded(SesionDto sesion)
    {
        if (loginViewModel is not null)
        {
            loginViewModel.LoginSucceeded -= OnLoginSucceeded;
            loginViewModel = null;
        }

        loginScope?.Dispose();
        loginScope = null;

        // SessionScope: NavigationStore + MainShell + child VMs (scoped por sesión)
        sessionScope = rootServices.CreateScope();
        mainShell = sessionScope.ServiceProvider.GetRequiredService<MainShellViewModel>();
        mainShell.LogoutRequested += OnLogoutRequested;
        window.Content = new MainShellView { DataContext = mainShell };
        rootServices.GetRequiredService<PlanificadorProcesos>().Iniciar();
    }

    private void OnLogoutRequested()
    {
        // Orden de cierre (contrato 04-contrato-startup): Clear → Cerrar → Scope.Dispose → Login
        var navegacion = sessionScope?.ServiceProvider.GetService<NavigationStore>();
        var aviso = navegacion?.MensajeCierreSesion;
        navegacion?.Clear();
        sessionScope?.ServiceProvider.GetService<SesionActual>()?.Cerrar();
        MostrarLogin(aviso);
    }

    private void DisposeSession()
    {
        rootServices.GetService<PlanificadorProcesos>()?.Detener();
        if (mainShell is not null)
        {
            mainShell.LogoutRequested -= OnLogoutRequested;
            mainShell.Dispose();
            mainShell = null;
        }

        sessionScope?.Dispose();
        sessionScope = null;
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;

        if (loginViewModel is not null)
        {
            loginViewModel.LoginSucceeded -= OnLoginSucceeded;
            loginViewModel = null;
        }

        DisposeSession();
        loginScope?.Dispose();
        loginScope = null;
    }
}
