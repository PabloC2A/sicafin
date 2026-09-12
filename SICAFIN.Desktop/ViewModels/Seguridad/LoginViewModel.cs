using System;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Desktop.Navigation;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Seguridad;

public partial class LoginViewModel : ViewModelBase
{
    public event Action<SesionDto>? LoginSucceeded;

    private readonly ISender _sender;

    [ObservableProperty]
    private string _codigoCajero = "admin";

    [ObservableProperty]
    private string _password = string.Empty;

    [ObservableProperty]
    private string _errorMessage = string.Empty;

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private bool _isPasswordVisible;

    public LoginViewModel(ISender sender) => _sender = sender;

    public LoginViewModel() : this(App.Servicios != null ? App.Servicios.GetRequiredService<ISender>() : null!) { }

    private bool _isResettingPassword;

    partial void OnCodigoCajeroChanged(string value)
    {
        if (!string.IsNullOrEmpty(ErrorMessage))
            ErrorMessage = string.Empty;
    }

    partial void OnPasswordChanged(string value)
    {
        if (_isResettingPassword) return;

        if (!string.IsNullOrEmpty(ErrorMessage))
            ErrorMessage = string.Empty;
    }

    [RelayCommand]
    private void TogglePasswordVisibility()
    {
        IsPasswordVisible = !IsPasswordVisible;
    }

    [RelayCommand]
    private async Task Login()
    {
        if (IsBusy) return;

        if (string.IsNullOrWhiteSpace(CodigoCajero) || string.IsNullOrWhiteSpace(Password))
        {
            ErrorMessage = "Código de usuario y contraseña son obligatorios.";
            return;
        }

        try
        {
            IsBusy = true;
            ErrorMessage = string.Empty;

            var r = await _sender.Send(new AutenticarUsuario(CodigoCajero.Trim(), Password));
            if (!r.EsExitoso)
            {
                _isResettingPassword = true;
                Password = string.Empty; // Limpiar clave para reintentar
                _isResettingPassword = false;

                ErrorMessage = string.Join(" ", r.Errores.Select(e => e.Mensaje));
                return;
            }

            var sesionActual = App.Servicios.GetService<SesionActual>();
            sesionActual?.Iniciar(r.Valor);

            LoginSucceeded?.Invoke(r.Valor);
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Error de comunicación con el sistema: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }
}
