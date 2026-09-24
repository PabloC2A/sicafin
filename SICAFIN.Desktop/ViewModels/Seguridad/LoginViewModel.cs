using System;
using System.Linq;
using System.Threading;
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

    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;

    [ObservableProperty]
    private string _codigoCajero = "admin";

    [ObservableProperty]
    private string _password = string.Empty;

    [ObservableProperty]
    private string _errorMessage = string.Empty;

    [ObservableProperty]
    private bool _isPasswordVisible;

    // Diseño Avalonia (previewer): sin contenedor. Runtime usa el ctor de 2 args (DI).
    public LoginViewModel()
    {
        _mediador = null!;
        _sesion = null!;
    }

    public LoginViewModel(IMediator mediador, SesionActual sesion)
    {
        _mediador = mediador ?? throw new ArgumentNullException(nameof(mediador));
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
    private async Task LoginAsync(CancellationToken ct)
    {
        if (IsBusy) return;

        if (string.IsNullOrWhiteSpace(CodigoCajero) || string.IsNullOrWhiteSpace(Password))
        {
            ErrorMessage = "Código de usuario y contraseña son obligatorios.";
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            ErrorMessage = string.Empty;

            var r = await _mediador.Send(new AutenticarUsuario(CodigoCajero.Trim(), Password), ct);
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
        }, ex => ErrorMessage = $"Error de comunicación con el sistema: {ex.Message}", tragarCancelacion: false);
    }
}
