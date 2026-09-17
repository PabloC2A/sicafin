using System;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Desktop.Navigation;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Seguridad;

/// <summary>
/// Cambio de la clave propia con confirmación local.
/// </summary>
public sealed partial class ClaveViewModel : ViewModelBase, IBusyState
{
    private readonly IMediator _mediador = null!;
    private readonly SesionActual _sesion = null!;
    private NavigationStore? _navigationStore;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBusy))]
    private bool _ocupado;

    public bool IsBusy => Ocupado;

    [ObservableProperty]
    private string _busyMessage = "Actualizando clave...";

    [ObservableProperty]
    private string _claveActual = string.Empty;

    [ObservableProperty]
    private string _claveNueva = string.Empty;

    [ObservableProperty]
    private string _confirmacion = string.Empty;

    public ClaveViewModel(IMediator mediador, SesionActual sesion)
    {
        _mediador = mediador;
        _sesion = sesion;
    }

    public ClaveViewModel() : this(
        App.Servicios != null ? App.Servicios.GetService<IMediator>()! : null!,
        App.Servicios != null ? App.Servicios.GetService<SesionActual>()! : null!) { }

    public void SetNavigationStore(NavigationStore navigationStore)
    {
        _navigationStore = navigationStore;
    }

    [RelayCommand]
    private async Task CambiarClaveAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(ClaveActual) || string.IsNullOrWhiteSpace(ClaveNueva))
        {
            _navigationStore?.ShowError("Actual y nueva son obligatorias.");
            return;
        }

        if (ClaveNueva.Length < 6)
        {
            _navigationStore?.ShowError("La nueva clave debe tener mínimo 6 caracteres.");
            return;
        }

        if (ClaveNueva != Confirmacion)
        {
            _navigationStore?.ShowError("La confirmación no coincide con la nueva clave.");
            return;
        }

        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new CambiarClave(_sesion.Id, ClaveActual, ClaveNueva), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess("Clave actualizada. Use la nueva en su próximo ingreso.");
            ClaveActual = ClaveNueva = Confirmacion = string.Empty;
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore?.ShowError(ex.Message);
        }
        finally
        {
            Ocupado = false;
        }
    }
}
