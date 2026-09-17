using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Personal.Consultas;
using SICAFIN.Application.Personal.Dtos;
using SICAFIN.Desktop.Navigation;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Ventanilla;

/// <summary>
/// Apertura de turno de ventanilla con fondo inicial.
/// </summary>
public sealed partial class CajaAperturaViewModel : ViewModelBase, IBusyState
{
    private readonly IMediator _mediador = null!;
    private readonly SesionActual _sesion = null!;
    private NavigationStore? _navigationStore;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBusy))]
    private bool _ocupado;

    public bool IsBusy => Ocupado;

    [ObservableProperty]
    private string _busyMessage = "Abriendo turno de ventanilla...";

    [ObservableProperty]
    private Guid _cajaId;

    [ObservableProperty]
    private Guid _cajeroId;

    [ObservableProperty]
    private decimal? _fondoInicial;

    public ObservableCollection<CajaDto> Cajas { get; } = [];
    public ObservableCollection<PersonalDto> Cajeros { get; } = [];

    public CajaAperturaViewModel(IMediator mediador, SesionActual sesion)
    {
        _mediador = mediador;
        _sesion = sesion;
        _ = CargarAsync(CancellationToken.None);
    }

    public CajaAperturaViewModel() : this(
        App.Servicios != null ? App.Servicios.GetService<IMediator>()! : null!,
        App.Servicios != null ? App.Servicios.GetService<SesionActual>()! : null!) { }

    public void SetNavigationStore(NavigationStore navigationStore)
    {
        _navigationStore = navigationStore;
    }

    [RelayCommand]
    private async Task AbrirAsync(CancellationToken ct)
    {
        if (CajaId == Guid.Empty)
        {
            _navigationStore?.ShowError("Seleccione una terminal de caja para abrir el turno.");
            return;
        }

        if (CajeroId == Guid.Empty)
        {
            _navigationStore?.ShowError("Seleccione el cajero responsable del turno.");
            return;
        }

        if (FondoInicial is null or < 0)
        {
            _navigationStore?.ShowError("El fondo inicial no puede ser negativo.");
            return;
        }

        try
        {
            Ocupado = true;
            var usuarioId = _sesion?.UsuarioId ?? "admin";
            var r = await _mediador.Send(new AbrirTurno(CajaId, CajeroId, FondoInicial.Value, usuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess($"Turno abierto correctamente con fondo de $ {FondoInicial:N2}.");
            _navigationStore?.SolicitarNavegacion("TurnoCaja");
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

    [RelayCommand]
    private void Volver()
    {
        _navigationStore?.SolicitarNavegacion("TurnoCaja");
    }

    private async Task CargarAsync(CancellationToken ct)
    {
        try
        {
            Ocupado = true;
            BusyMessage = "Cargando terminales de caja y cajeros...";

            var rCajas = await _mediador.Send(new ListarCajas(true), ct);
            if (rCajas.EsExitoso)
            {
                Cajas.Clear();
                foreach (var c in rCajas.Valor)
                {
                    Cajas.Add(c);
                }

                if (CajaId == Guid.Empty && Cajas.Count > 0)
                {
                    CajaId = Cajas[0].Id;
                }
            }

            var rPersonal = await _mediador.Send(new ListarPersonal(true), ct);
            if (rPersonal.EsExitoso)
            {
                Cajeros.Clear();
                foreach (var p in rPersonal.Valor)
                {
                    Cajeros.Add(p);
                }

                if (CajeroId == Guid.Empty && Cajeros.Count > 0)
                {
                    CajeroId = Cajeros[0].Id;
                }
            }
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
