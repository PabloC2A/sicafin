using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Pagination;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Ventanilla;

/// <summary>
/// Referencia de navegación a un turno concreto.
/// </summary>
public sealed record TurnoCajaParams(Guid TurnoId);

/// <summary>Historial de turnos con filtro por terminal y detalle de movimientos.</summary>
public sealed partial class CajaHistorialViewModel : PagedViewModelBase<TurnoCajaDto>
{
    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly NavigationStore _navigationStore;

    private long _revisionCarga;
    private Task<T> EnviarAsync<T>(IRequest<T> solicitud, CancellationToken ct)
    {
        var vida = TokenVida; var version = _sesion.Version; var revision = _revisionCarga;
        return SolicitudVigente.EnviarAsync(_mediador, solicitud, _sesion,
            () => !vida.IsCancellationRequested && version == _sesion.Version && revision == _revisionCarga, vida, ct);
    }

    private Guid? _turnoDestinoId;
    public void SeleccionarDesdeAviso(Guid turnoId)
    {
        _turnoDestinoId = turnoId;
        SeleccionarDestino();
    }

    private void SeleccionarDestino()
    {
        if (!_consultaCargada || _turnoDestinoId is not { } id) return;

        _turnoDestinoId = null;
        var filtrados = FilterItems(SearchText).ToList();
        var posicion = filtrados.FindIndex(t => t.Id == id);
        if (posicion < 0) return;

        CurrentPage = posicion / ItemsPerPage + 1;
        UpdatePagination();
        TurnoSeleccionado = filtrados[posicion];
    }

    private bool _consultaCargada;
    private Guid? _cajaConsultadaId;
    public bool FiltroPendiente => _consultaCargada && CajaFiltroId != _cajaConsultadaId;
    public string ContextoConsulta => !_consultaCargada ? "Consulta los turnos de todos los equipos o selecciona uno." : _cajaConsultadaId is null ? "Consulta cargada: todos los equipos de caja." : $"Consulta cargada: {Cajas.FirstOrDefault(c => c.Id == _cajaConsultadaId)?.Nombre ?? "equipo seleccionado"}.";
    [ObservableProperty] private string _errorEquipos = string.Empty;
    public bool HayErrorEquipos => !string.IsNullOrWhiteSpace(ErrorEquipos);
    [ObservableProperty] private string _errorCarga = string.Empty;
    public bool HayErrorCarga => !string.IsNullOrWhiteSpace(ErrorCarga);
    public bool MostrarVacio => _consultaCargada && !IsBusy && !HayErrorCarga && TotalItems == 0;
    public string TituloVacio => string.IsNullOrWhiteSpace(SearchText) ? "No hay turnos en esta consulta" : "Sin coincidencias en el historial";
    public bool HaySeleccion => TurnoSeleccionado is not null;
    public bool HayMovimientos => Movimientos.Count > 0;
    public bool SeleccionSinMovimientos => HaySeleccion && !HayMovimientos;
    public string ContextoSeleccion => TurnoSeleccionado is null ? "Selecciona un turno para revisar sus movimientos." : $"Turno del {TurnoSeleccionado.AperturaEn:dd/MM/yyyy HH:mm} · Operador: {TurnoSeleccionado.OperadorUsuario} · Abierto por: {TurnoSeleccionado.AbiertoPor}";
    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName == nameof(ErrorEquipos)) OnPropertyChanged(nameof(HayErrorEquipos));
        if (e.PropertyName == nameof(DisplayedItems) && TurnoSeleccionado is not null
            && !DisplayedItems.Any(t => t.Id == TurnoSeleccionado.Id)) TurnoSeleccionado = null;
        if (e.PropertyName is nameof(IsBusy) or nameof(ErrorCarga) or nameof(TotalItems) or nameof(SearchText) or nameof(CajaFiltroId))
        {
            OnPropertyChanged(nameof(HayErrorCarga));
            OnPropertyChanged(nameof(MostrarVacio));
            OnPropertyChanged(nameof(TituloVacio));
            OnPropertyChanged(nameof(ContextoConsulta));
            OnPropertyChanged(nameof(FiltroPendiente));
        }
    }

    [ObservableProperty]
    private Guid? _cajaFiltroId;

    [ObservableProperty]
    private TurnoCajaDto? _turnoSeleccionado;

    public ObservableCollection<CajaDto> Cajas { get; } = [];
    public IReadOnlyList<EquipoCajaOpcion> OpcionesCajas { get; private set; } = [];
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
            t.OperadorUsuario.Contains(filtro, StringComparison.OrdinalIgnoreCase) ||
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
        OnPropertyChanged(nameof(HaySeleccion));
        OnPropertyChanged(nameof(HayMovimientos));
        OnPropertyChanged(nameof(SeleccionSinMovimientos));
        OnPropertyChanged(nameof(ContextoSeleccion));
    }

    [RelayCommand]
    private async Task FiltrarAsync(CancellationToken ct)
    {
        if (IsBusy) return;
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
    private async Task RecargarAsync(CancellationToken ct)
    {
        if (IsBusy) return;
        await CargarAsync(ct);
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

            ErrorEquipos = string.Empty;
            var rCajas = await EnviarAsync(new ListarCajas(false), ct);
            if (rCajas.EsExitoso)
            {
                var cajaAnterior = CajaFiltroId;
                Cajas.Clear();
                foreach (var c in rCajas.Valor)
                {
                    Cajas.Add(c);
                }

                OpcionesCajas = Cajas.Select(c => new EquipoCajaOpcion(c.Id, c.Nombre)).ToArray();
                OnPropertyChanged(nameof(OpcionesCajas));
                var cajaVigente = Cajas.Any(c => c.Id == cajaAnterior) ? cajaAnterior : null;
                if (CajaFiltroId == cajaVigente)
                    OnPropertyChanged(nameof(CajaFiltroId));
                else
                    CajaFiltroId = cajaVigente;
            }

            else
            {
                ErrorEquipos = "No se pudo actualizar la lista de equipos. Puedes consultar todos los equipos o usar Recargar para reintentar.";
                _navigationStore.MostrarErrores(rCajas.Errores);
            }
            await CargarTurnosAsync(ct);
        }, ex =>
        {
            ErrorCarga = "No se pudo cargar el historial. Usa Recargar para reintentar.";
            _navigationStore.MostrarErrorInesperado(ex);
        });
    }

    private async Task CargarTurnosAsync(CancellationToken ct)
    {
        _revisionCarga++;
        await EjecutarOperacionAsync(async () =>
        {
            ErrorCarga = string.Empty;
            var cajaSolicitada = CajaFiltroId;
            var r = await EnviarAsync(new ListarTurnos(cajaSolicitada, null), ct);
            if (!r.EsExitoso)
            {
                ErrorCarga = "No se pudo actualizar el historial. Los datos anteriores se conservan; vuelve a consultar.";
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _consultaCargada = true;
            _cajaConsultadaId = cajaSolicitada;
            TurnoSeleccionado = null;
            CurrentPage = 1;
            Turnos.Clear();
            foreach (var t in r.Valor.OrderByDescending(t => t.AperturaEn))
            {
                Turnos.Add(t);
            }

            UpdatePagination();
            SeleccionarDestino();

            if (Turnos.Count == 0)
            {
                _navigationStore.MostrarInformacion("No hay turnos registrados en este equipo.");
            }
        }, ex =>
        {
            ErrorCarga = "No se pudo actualizar el historial. Los datos anteriores se conservan; vuelve a consultar.";
            _navigationStore.MostrarErrorInesperado(ex);
        });
    }
}
