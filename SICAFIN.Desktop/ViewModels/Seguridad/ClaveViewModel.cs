using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.Presentation.Messages;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Seguridad;

/// <summary>
/// Cambio de la clave propia con confirmación local.
/// </summary>
public sealed partial class ClaveViewModel : ViewModelBase
{
    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly NavigationStore _navigationStore;
    private readonly ObservadorSesion _observadorSesion;

    [ObservableProperty]
    private string _claveActual = string.Empty;

    [ObservableProperty]
    private string _claveNueva = string.Empty;

    [ObservableProperty]
    private string _confirmacion = string.Empty;

    [ObservableProperty]
    private string _errorCambio = string.Empty;

    /// <summary>Medidor de fuerza de la nueva clave (0 a 4).</summary>
    public int NivelFuerza
    {
        get
        {
            if (string.IsNullOrEmpty(ClaveNueva))
            {
                return 0;
            }

            if (ClaveNueva.Length < 8)
            {
                return 1;
            }

            var nivel = 2;
            int variedades = 0;
            if (ClaveNueva.Any(char.IsLower)) variedades++;
            if (ClaveNueva.Any(char.IsUpper)) variedades++;
            if (ClaveNueva.Any(char.IsDigit)) variedades++;
            if (ClaveNueva.Any(c => !char.IsLetterOrDigit(c))) variedades++;
            if (ClaveNueva.Length >= 12 && variedades >= 3) nivel++;
            if (ClaveNueva.Length >= 14 && variedades == 4) nivel++;
            return nivel;
        }
    }

    public string TextoFuerza => NivelFuerza switch
    {
        0 => "Escriba la nueva clave",
        1 => "Fuerza: débil",
        2 => "Fuerza: aceptable",
        3 => "Fuerza: fuerte",
        _ => "Fuerza: muy fuerte",
    };

    public ClaveViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore)
    {
        BusyMessage = "Actualizando clave...";
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
        _observadorSesion = new ObservadorSesion(sesion, LimpiarClaves);
    }

    partial void OnClaveActualChanged(string value)
    {
        ErrorCambio = string.Empty;
        RevalidarSiTieneError(nameof(ClaveActual), ValidarClaves);
        RevalidarSiTieneError(nameof(ClaveNueva), ValidarClaves);
        CambiarClaveCommand.NotifyCanExecuteChanged();
    }

    partial void OnClaveNuevaChanged(string value)
    {
        OnPropertyChanged(nameof(NivelFuerza));
        OnPropertyChanged(nameof(TextoFuerza));
        ErrorCambio = string.Empty;
        RevalidarSiTieneError(nameof(ClaveActual), ValidarClaves);
        RevalidarSiTieneError(nameof(ClaveNueva), ValidarClaves);
        RevalidarSiTieneError(nameof(Confirmacion), ValidarConfirmacion);
        CambiarClaveCommand.NotifyCanExecuteChanged();
    }

    partial void OnConfirmacionChanged(string value)
    {
        ErrorCambio = string.Empty;
        RevalidarSiTieneError(nameof(Confirmacion), ValidarConfirmacion);
        CambiarClaveCommand.NotifyCanExecuteChanged();
    }

    private bool PuedeCambiarClave() =>
        ObtenerError(nameof(ClaveActual)) is null
        && ObtenerError(nameof(ClaveNueva)) is null
        && ObtenerError(nameof(Confirmacion)) is null;

    private bool ValidarClaves()
    {
        bool valido = ValidarRequerido(ClaveActual, nameof(ClaveActual), "clave actual");
        valido &= ValidarRequerido(ClaveNueva, nameof(ClaveNueva), "clave nueva");
        if (valido && ClaveNueva.Length < PoliticaCredencialesUi.LongitudMinimaClave)
        {
            AsignarError(nameof(ClaveNueva), $"La nueva clave debe tener mínimo {PoliticaCredencialesUi.LongitudMinimaClave} caracteres.");
            valido = false;
        }
        else if (valido && ClaveNueva.Length > PoliticaCredencialesUi.LongitudMaximaClave)
        {
            AsignarError(nameof(ClaveNueva), $"La nueva clave no puede superar {PoliticaCredencialesUi.LongitudMaximaClave} caracteres.");
            valido = false;
        }
        else if (valido && string.Equals(ClaveActual, ClaveNueva, StringComparison.Ordinal))
        {
            AsignarError(nameof(ClaveNueva), "La nueva contraseña debe ser distinta de la actual.");
            valido = false;
        }

        return valido;
    }

    private bool ValidarConfirmacion()
    {
        bool valido = ClaveNueva == Confirmacion;
        AsignarError(
            nameof(Confirmacion),
            valido ? null : "La confirmación no coincide con la nueva clave.");
        return valido;
    }

    [RelayCommand(CanExecute = nameof(PuedeCambiarClave))]
    private async Task CambiarClaveAsync(CancellationToken ct)
    {
        if (!_sesion.Autenticado || Ocupado || TokenVida.IsCancellationRequested) return;
        ErrorCambio = string.Empty;
        bool valido = ValidarClaves();
        valido &= ValidarConfirmacion();
        if (!valido)
        {
            CambiarClaveCommand.NotifyCanExecuteChanged();
            return;
        }

        using var ligada = CancellationTokenSource.CreateLinkedTokenSource(ct, TokenVida);
        var sesion = new SesionDeOperacion(_sesion, ligada.Token);
        var usuario = _sesion.Id;
        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new CambiarClave(usuario, ClaveActual, ClaveNueva), ligada.Token);
            if (!sesion.SigueAutenticada()) return;
            if (!r.EsExitoso)
            {
                ErrorCambio = MensajesError.Unir(r.Errores);
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            ClaveActual = ClaveNueva = Confirmacion = string.Empty;
            _navigationStore.SolicitarCierreSesion("Clave actualizada. Vuelva a ingresar con su nueva contraseña.");
        }, ex =>
        {
            if (!sesion.SigueAutenticada()) return;
            ErrorCambio = "No se pudo actualizar la contraseña. Intenta de nuevo.";
            _navigationStore.MostrarErrorInesperado(ex);
        });
    }

    protected override void AlDesactivar()
    {
        _observadorSesion.Detener();
        LimpiarClaves();
    }

    protected override void AlActivar() => _observadorSesion.Iniciar();

    private void LimpiarClaves()
    {
        ClaveActual = ClaveNueva = Confirmacion = string.Empty;
        ErrorCambio = string.Empty;
        LimpiarErrores();
    }
}
