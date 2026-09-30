using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Desktop.Navigation;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Ventanilla;

/// <summary>
/// Historial de turnos con filtro por terminal y detalle de movimientos.
/// </summary>
public sealed partial class CajaHistorialViewModel : PagedViewModelBase<TurnoCajaDto>
{
    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly NavigationStore _navigationStore;

    [ObservableProperty]
    private Guid? _cajaFiltroId;

    [ObservableProperty]
    private TurnoCajaDto? _turnoSeleccionado;

    public ObservableCollection<CajaDto> Cajas { get; } = [];
    public ObservableCollection<TurnoCajaDto> Turnos { get; } = [];
    public ObservableCollection<MovimientoCajaDto> Movimientos { get; } = [];

    /// <summary>
    /// El historial se pagina en memoria (DisplayedItems): la fuente
    /// completa queda en <see cref="Turnos"/> para el orden y el detalle.
    /// </summary>
    protected override IEnumerable<TurnoCajaDto> FilterItems(string search)
    {
        if (string.IsNullOrWhiteSpace(search))
        {
            return Turnos;
        }

        var filtro = search.Trim();
        return Turnos.Where(t =>
            t.AbiertoPor.Contains(filtro, StringComparison.OrdinalIgnoreCase) ||
            t.Estado.Contains(filtro, StringComparison.OrdinalIgnoreCase));
    }

    public CajaHistorialViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore)
    {
        BusyMessage = "Cargando historial de turnos...";
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
        IniciarCarga(CargarAsync, _navigationStore.MostrarErrorInesperado);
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
        SearchText = string.Empty;
        IniciarCarga(CargarTurnosAsync, _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand]
    private void Volver()
    {
        _navigationStore.IrATurno();
    }

    private async Task CargarAsync(CancellationToken ct)
    {
        await EjecutarOperacionAsync(async () =>
        {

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
        }, _navigationStore.MostrarErrorInesperado);
    }

    private async Task CargarTurnosAsync(CancellationToken ct)
    {
        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new ListarTurnos(CajaFiltroId, null), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            Turnos.Clear();
            foreach (var t in r.Valor.OrderByDescending(t => t.AperturaEn))
            {
                Turnos.Add(t);
            }

            UpdatePagination();

            if (Turnos.Count == 0)
            {
                _navigationStore.ShowError("No hay turnos registrados en este equipo.");
            }
        }, _navigationStore.MostrarErrorInesperado);
    }
}
