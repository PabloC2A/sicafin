using System.Threading.Tasks;
using System.Threading;
using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Logging;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.Presentation.Messages;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Seguridad;

public sealed partial class LoginViewModel : ViewModelBase
{
    public event Action<SesionDto>? LoginSucceeded;

    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly ILogger<LoginViewModel> _logger;
    [ObservableProperty]
    private string _codigoCajero = string.Empty;

    [ObservableProperty]
    private string _password = string.Empty;

    [ObservableProperty]
    private string _errorMessage = string.Empty;

    [ObservableProperty]
    private bool _isPasswordVisible;

    // Diseño Avalonia (previewer): sin contenedor. Runtime usa el constructor con servicios (DI).
    public LoginViewModel()
    {
        _mediador = null!;
        _sesion = null!;
        _logger = NullLogger<LoginViewModel>.Instance;
    }

    public LoginViewModel(IMediator mediador, SesionActual sesion, ILogger<LoginViewModel>? logger = null)
    {
        _mediador = mediador ?? throw new ArgumentNullException(nameof(mediador));
        _sesion = sesion ?? throw new ArgumentNullException(nameof(sesion));
        _logger = logger ?? NullLogger<LoginViewModel>.Instance;
    }

    private bool _isResettingPassword;

    partial void OnCodigoCajeroChanged(string value)
    {
        if (!string.IsNullOrEmpty(ErrorMessage))
            ErrorMessage = string.Empty;
    }

    partial void OnPasswordChanged(string value)
    {
        if (string.IsNullOrEmpty(value)) IsPasswordVisible = false;
        if (_isResettingPassword) return;

        if (!string.IsNullOrEmpty(ErrorMessage))
            ErrorMessage = string.Empty;
    }

    [RelayCommand]
    private void TogglePasswordVisibility()
    {
        if (!IsBusy) IsPasswordVisible = !IsPasswordVisible;
    }

    [RelayCommand]
    private async Task LoginAsync(CancellationToken ct)
    {
        if (IsBusy) return;
        IsPasswordVisible = false;

        if (string.IsNullOrWhiteSpace(CodigoCajero) || string.IsNullOrWhiteSpace(Password))
        {
            ErrorMessage = "Escriba su código y contraseña.";
            return;
        }

        if (CodigoCajero.Trim().Length > PoliticaCredencialesUi.LongitudMaximaCodigo)
        {
            ErrorMessage = $"El usuario no puede superar {PoliticaCredencialesUi.LongitudMaximaCodigo} caracteres.";
            LimpiarPassword();
            return;
        }

        if (Password.Length > PoliticaCredencialesUi.LongitudMaximaClave)
        {
            ErrorMessage = $"La contraseña no puede superar {PoliticaCredencialesUi.LongitudMaximaClave} caracteres.";
            LimpiarPassword();
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            ErrorMessage = string.Empty;

            var r = await _mediador.Send(new AutenticarUsuario(CodigoCajero.Trim(), Password), ct);
            if (!r.EsExitoso)
            {
                LimpiarPassword();

                ErrorMessage = MensajesError.Unir(r.Errores);
                return;
            }

            LimpiarPassword();
            _sesion.Iniciar(r.Valor);

            LoginSucceeded?.Invoke(r.Valor);
        }, ex =>
        {
            LimpiarPassword();
            ErrorMessage = ErroresInesperados.Registrar(_logger, ex, "Inicio de sesión");
        }, tragarCancelacion: false);
    }

    private void LimpiarPassword()
    {
        _isResettingPassword = true;
        Password = string.Empty;
        IsPasswordVisible = false;
        _isResettingPassword = false;
    }
}
