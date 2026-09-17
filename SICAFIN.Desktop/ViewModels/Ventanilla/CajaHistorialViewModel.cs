using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Desktop.Navigation;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Ventanilla;

/// <summary>
/// Historial de turnos con filtro por terminal y detalle de movimientos.
/// </summary>
public sealed partial class CajaHistorialViewModel : ViewModelBase, IBusyState
{
    private readonly IMediator _mediador = null!;
    private readonly SesionActual _sesion = null!;
    private NavigationStore? _navigationStore;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBusy))]
    private bool _ocupado;

    public bool IsBusy => Ocupado;

    [ObservableProperty]
    private string _busyMessage = "Cargando historial de turnos...";

    [ObservableProperty]
    private Guid? _cajaFiltroId;

    [ObservableProperty]
    private TurnoCajaDto? _turnoSeleccionado;

    public ObservableCollection<CajaDto> Cajas { get; } = [];
    public ObservableCollection<TurnoCajaDto> Turnos { get; } = [];
    public ObservableCollection<MovimientoCajaDto> Movimientos { get; } = [];

    public CajaHistorialViewModel(IMediator mediador, SesionActual sesion)
    {
        _mediador = mediador;
        _sesion = sesion;
        _ = CargarAsync(CancellationToken.None);
    }

    public CajaHistorialViewModel() : this(
        App.Servicios != null ? App.Servicios.GetService<IMediator>()! : null!,
        App.Servicios != null ? App.Servicios.GetService<SesionActual>()! : null!) { }

    public void SetNavigationStore(NavigationStore navigationStore)
    {
        _navigationStore = navigationStore;
    }

    partial void OnTurnoSeleccionadoChanged(TurnoCajaDto? value)
    {
        Movimientos.Clear();
        if (value != null)
        {
            foreach (var m in value.Movimientos.OrderByDescending(x => x.Fecha))
            {
                Movimientos.Add(m);
            }
        }
    }

    [RelayCommand]
    private async Task FiltrarAsync(CancellationToken ct)
    {
        await CargarTurnosAsync(ct);
    }

    [RelayCommand]
    private void LimpiarFiltro()
    {
        CajaFiltroId = null;
        _ = CargarTurnosAsync(CancellationToken.None);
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

            var rCajas = await _mediador.Send(new ListarCajas(false), ct);
            if (rCajas.EsExitoso)
            {
                Cajas.Clear();
                foreach (var c in rCajas.Valor)
                {
                    Cajas.Add(c);
                }
            }

            await CargarTurnosAsync(ct);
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

    private async Task CargarTurnosAsync(CancellationToken ct)
    {
        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new ListarTurnos(CajaFiltroId, false), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            Turnos.Clear();
            foreach (var t in r.Valor.OrderByDescending(t => t.AperturaEn))
            {
                Turnos.Add(t);
            }

            if (Turnos.Count == 0)
            {
                _navigationStore?.ShowError("No hay turnos registrados para esta terminal.");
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
