using System;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Desktop.Navigation;
using SICAFIN.Desktop.Navigation.Services;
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

    [ObservableProperty]
    private string _claveActual = string.Empty;

    [ObservableProperty]
    private string _claveNueva = string.Empty;

    [ObservableProperty]
    private string _confirmacion = string.Empty;

    public ClaveViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore)
    {
        BusyMessage = "Actualizando clave...";
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
    }

    partial void OnClaveActualChanged(string value)
    {
        RevalidarSiTieneError(nameof(ClaveActual), ValidarClaves);
        RevalidarSiTieneError(nameof(ClaveNueva), ValidarClaves);
        CambiarClaveCommand.NotifyCanExecuteChanged();
    }

    partial void OnClaveNuevaChanged(string value)
    {
        RevalidarSiTieneError(nameof(ClaveActual), ValidarClaves);
        RevalidarSiTieneError(nameof(ClaveNueva), ValidarClaves);
        RevalidarSiTieneError(nameof(Confirmacion), ValidarConfirmacion);
        CambiarClaveCommand.NotifyCanExecuteChanged();
    }

    partial void OnConfirmacionChanged(string value)
    {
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
        if (valido && ClaveNueva.Length < 6)
        {
            AsignarError(nameof(ClaveNueva), "La nueva clave debe tener mínimo 6 caracteres.");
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
        bool valido = ValidarClaves();
        valido &= ValidarConfirmacion();
        if (!valido)
        {
            CambiarClaveCommand.NotifyCanExecuteChanged();
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new CambiarClave(_sesion.Id, ClaveActual, ClaveNueva), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.ShowSuccess("Clave actualizada. Use la nueva en su próximo ingreso.");
            ClaveActual = ClaveNueva = Confirmacion = string.Empty;
        }, _navigationStore.MostrarErrorInesperado);
    }
}
