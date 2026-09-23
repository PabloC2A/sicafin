using System;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Seguridad;

public partial class LoginViewModel : ViewModelBase
{
    public event Action<SesionDto>? LoginSucceeded;

    private readonly ISender _sender;
    private readonly SesionActual _sesion;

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

    // Diseño Avalonia (previewer): sin contenedor. Runtime usa el ctor de 2 args (DI).
    public LoginViewModel()
    {
        _sender = null!;
        _sesion = null!;
    }

    public LoginViewModel(ISender sender, SesionActual sesion)
    {
        _sender = sender ?? throw new ArgumentNullException(nameof(sender));
        _sesion = sesion ?? throw new ArgumentNullException(nameof(sesion));
    }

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

            _sesion.Iniciar(r.Valor);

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
