using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using System.Windows.Input;
using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Desktop.Navigation.Models;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.Shell;
using SICAFIN.Desktop.Presentation.Pagination;
using SICAFIN.Desktop.Services;
using SICAFIN.Domain.Clientes;

namespace SICAFIN.Desktop.ViewModels.Socios;

/// <summary>
/// Padrón de socios: búsqueda, filtro por estado y paginación servidor
/// (equivale a clients.component de Mifos). Habla solo con Application.
/// </summary>
public sealed partial class SociosListViewModel : ViewModelBase, IPaginable
{
    private Task<T> EnviarAsync<T>(IRequest<T> solicitud, CancellationToken ct) =>
        SolicitudVigente.EnviarAsync(_mediador, solicitud, _sesion, () => true, TokenVida, ct);

    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly ObservadorSesion _observadorSesion;
    private readonly NavigationStore _navigationStore;

    [ObservableProperty]
    private string? _busqueda;

    [ObservableProperty]
    private string _estadoFiltro = "Todos";

    [ObservableProperty]
    private ClienteDto? _seleccionado;

    [ObservableProperty]
    private int _paginaActual = 1;

    [ObservableProperty]
    private int _totalPaginas = 1;

    [ObservableProperty]
    private int _totalRegistros;

    [ObservableProperty]
    private int _tamanoPagina = 8;

    [ObservableProperty]
    private string? _columnaOrden;

    [ObservableProperty]
    private bool _ordenAscendente = true;

    public ObservableCollection<ClienteDto> Socios { get; } = [];
    public string[] EstadosFiltro { get; } =
    [
        "Todos",
        nameof(EstadoCliente.Pendiente),
        nameof(EstadoCliente.Activo),
        nameof(EstadoCliente.Suspendido),
        nameof(EstadoCliente.Rechazado),
        nameof(EstadoCliente.Cerrado),
        nameof(EstadoCliente.Retirado),
    ];

    public int CurrentPage => PaginaActual;
    int IPaginable.TotalPages => TotalPaginas;
    public int ShowingFrom => TotalRegistros == 0 ? 0 : ((PaginaActual - 1) * TamanoPagina) + 1;
    public int ShowingTo => Math.Min(PaginaActual * TamanoPagina, TotalRegistros);
    public int TotalItems => TotalRegistros;
    private bool _consultaCargada;
    private bool _consultaFallida;
    private string? _busquedaAplicada;
    private string _estadoAplicado = "Todos";
    private bool _abriendoFicha;
    private bool _inicializado;
    private CancellationTokenSource? _filtroAutomaticoCts;
    private bool _restableciendoFiltros;
    private ResumenSociosDto? _resumen;

    [ObservableProperty]
    private bool _resumenNoDisponible;

    public string TotalPadron => FormatearResumen(_resumen?.Total);
    public string TotalActivos => FormatearResumen(_resumen?.Activos);
    public string TotalPendientes => FormatearResumen(_resumen?.Pendientes);
    public string TotalSuspendidos => FormatearResumen(_resumen?.Suspendidos);
    public string TotalRechazados => FormatearResumen(_resumen?.Rechazados);
    public string TotalCerrados => FormatearResumen(_resumen?.Cerrados);
    public string TotalRetirados => FormatearResumen(_resumen?.Retirados);

    private static string FormatearResumen(int? cantidad) =>
        cantidad?.ToString("N0", CultureInfo.CurrentCulture) ?? "—";

    private void PublicarResumen(ResumenSociosDto? resumen)
    {
        _resumen = resumen;
        OnPropertyChanged(nameof(TotalPadron));
        OnPropertyChanged(nameof(TotalActivos));
        OnPropertyChanged(nameof(TotalPendientes));
        OnPropertyChanged(nameof(TotalSuspendidos));
        OnPropertyChanged(nameof(TotalRechazados));
        OnPropertyChanged(nameof(TotalCerrados));
        OnPropertyChanged(nameof(TotalRetirados));
    }

    private async Task<ResumenSociosDto?> ConsultarResumenAsync(CancellationToken ct)
    {
        var consulta = await EnviarAsync(new ObtenerResumenSocios(), ct);
        if (consulta is not { EsExitoso: true }) return null;

        var resumen = consulta.Valor;
        var sumaPorEstado = resumen.Activos + resumen.Pendientes + resumen.Suspendidos +
            resumen.Rechazados + resumen.Cerrados + resumen.Retirados;
        return sumaPorEstado == resumen.Total ? resumen : null;
    }

    public bool MostrarVacio => !IsBusy && _consultaCargada && !_consultaFallida && TotalRegistros == 0;
    public bool MostrarResultados => !IsBusy && _consultaCargada && !_consultaFallida && Socios.Count > 0;
    public bool ConsultaFallida => !IsBusy && _consultaFallida;
    public bool HayFiltros => HayFiltrosAplicados || !string.IsNullOrWhiteSpace(Busqueda) || EstadoFiltro != "Todos";
    public bool HayFiltrosAplicados => !string.IsNullOrWhiteSpace(_busquedaAplicada) || _estadoAplicado != "Todos";
    public bool HayCambiosSinAplicar => _consultaCargada &&
        (NormalizarBusqueda(Busqueda) != _busquedaAplicada || EstadoFiltro != _estadoAplicado);
    public string TituloVacio => HayFiltrosAplicados ? "Sin socios con estos filtros" : "No hay socios registrados";
    public string MensajeVacio => HayFiltrosAplicados
        ? "Pruebe otro nombre, documento o estado, o restablezca los filtros."
        : "Use Registrar socio para iniciar un registro.";
    public string ContextoSeleccion => Seleccionado is null ? "Sin socio seleccionado"
        : $"{Seleccionado.NombreCompleto} · {Seleccionado.NumeroCliente}";

    private static string? NormalizarBusqueda(string? texto) => string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName is nameof(IsBusy) or nameof(Busqueda) or nameof(EstadoFiltro))
        {
            NotificarEstadoConsulta();
            VerFichaCommand.NotifyCanExecuteChanged();
        }
    }

    private void NotificarEstadoConsulta()
    {
        OnPropertyChanged(nameof(MostrarVacio));
        OnPropertyChanged(nameof(MostrarResultados));
        OnPropertyChanged(nameof(ConsultaFallida));
        OnPropertyChanged(nameof(HayFiltros));
        OnPropertyChanged(nameof(HayFiltrosAplicados));
        OnPropertyChanged(nameof(HayCambiosSinAplicar));
        OnPropertyChanged(nameof(TituloVacio));
        OnPropertyChanged(nameof(MensajeVacio));
    }

    partial void OnSeleccionadoChanged(ClienteDto? value)
    {
        OnPropertyChanged(nameof(ContextoSeleccion));
        VerFichaCommand.NotifyCanExecuteChanged();
    }

    partial void OnBusquedaChanged(string? value) => ProgramarFiltroAutomatico(350);

    partial void OnEstadoFiltroChanged(string value) => ProgramarFiltroAutomatico(0);

    private void ProgramarFiltroAutomatico(int demoraMilisegundos)
    {
        if (_restableciendoFiltros) return;
        _filtroAutomaticoCts?.Cancel();
        _filtroAutomaticoCts?.Dispose();
        var cts = CancellationTokenSource.CreateLinkedTokenSource(TokenVida);
        _filtroAutomaticoCts = cts;
        _ = AplicarFiltroAutomaticoAsync(demoraMilisegundos, cts);
    }

    private async Task AplicarFiltroAutomaticoAsync(int demoraMilisegundos, CancellationTokenSource cts)
    {
        var token = cts.Token;
        try
        {
            if (demoraMilisegundos > 0)
                await Task.Delay(demoraMilisegundos, token);
            while (IsBusy)
                await Task.Delay(50, token);
            if (!cts.IsCancellationRequested)
                await CargarSociosAsync(1, token, aplicarFiltros: true);
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested)
        {
            // Una entrada más reciente reemplazó esta búsqueda.
        }
    }

    protected override void AlDesactivar()
    {
        _filtroAutomaticoCts?.Cancel();
        _observadorSesion.Detener();
    }

    protected override void AlActivar()
    {
        _observadorSesion.Iniciar();
        _abriendoFicha = false;
        VerFichaCommand.NotifyCanExecuteChanged();
    }

    private bool PuedeVerFicha() => Seleccionado is not null && !IsBusy && !_abriendoFicha && !_consultaFallida && !TokenVida.IsCancellationRequested;

    ICommand IPaginable.PreviousPageCommand => PreviousPageCommand;
    ICommand IPaginable.NextPageCommand => NextPageCommand;
    ICommand IPaginable.GoToPageCommand => GoToPageCommand;

    public IEnumerable<int> PageNumbers
    {
        get
        {
            var fin = Math.Min(TotalPaginas, Math.Max(PaginaActual + 2, 5));
            var inicio = Math.Max(1, fin - 4);
            return Enumerable.Range(inicio, fin - inicio + 1);
        }
    }

    public SociosListViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore)
        : this(mediador, sesion, navigationStore, iniciarCarga: true)
    {
    }

    internal SociosListViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore, bool iniciarCarga)
    {
        BusyMessage = "Cargando lista de socios...";
        _mediador = mediador;
        _sesion = sesion;
        _observadorSesion = new ObservadorSesion(sesion, () => OnPropertyChanged(nameof(PuedeRegistrarSocio)));
        _navigationStore = navigationStore;
        if (iniciarCarga) Inicializar(null);
    }

    internal void Inicializar(SociosPadronContext? contexto)
    {
        if (_inicializado) return;
        _inicializado = true;

        if (contexto is null || contexto.VersionSesion != _sesion.Version ||
            !PermisosPorRuta.PuedeNavegar(Rutas.Socios, _sesion.Tiene))
        {
            IniciarCarga(BuscarAsync, _navigationStore.MostrarErrorInesperado);
            return;
        }

        _restableciendoFiltros = true;
        try
        {
            Busqueda = contexto.Busqueda;
            EstadoFiltro = contexto.Estado;
            ColumnaOrden = contexto.ColumnaOrden;
            OrdenAscendente = contexto.OrdenAscendente;
        }
        finally
        {
            _restableciendoFiltros = false;
        }

        IniciarCarga(ct => CargarSociosAsync(contexto.Pagina, ct, aplicarFiltros: true,
            actualizarResumen: true, seleccionarSocio: contexto.SocioSeleccionadoId), _navigationStore.MostrarErrorInesperado);
    }

    partial void OnPaginaActualChanged(int value)
    {
        OnPropertyChanged(nameof(CurrentPage));
        OnPropertyChanged(nameof(ShowingFrom));
        OnPropertyChanged(nameof(ShowingTo));
        OnPropertyChanged(nameof(PageNumbers));
    }

    partial void OnTotalPaginasChanged(int value)
    {
        OnPropertyChanged(nameof(IPaginable.TotalPages));
        OnPropertyChanged(nameof(PageNumbers));
    }

    partial void OnTotalRegistrosChanged(int value)
    {
        OnPropertyChanged(nameof(ShowingFrom));
        OnPropertyChanged(nameof(ShowingTo));
        OnPropertyChanged(nameof(TotalItems));
        OnPropertyChanged(nameof(MostrarVacio));
    }

    private async Task CancelarFiltroAutomaticoAsync()
    {
        var anterior = Interlocked.Exchange(ref _filtroAutomaticoCts, null);
        if (anterior is null) return;
        try { await anterior.CancelAsync(); }
        catch (ObjectDisposedException) { }
    }

    [RelayCommand]
    private async Task BuscarAsync(CancellationToken ct)
    {
        await CancelarFiltroAutomaticoAsync();
        await CargarSociosAsync(1, ct, aplicarFiltros: true, actualizarResumen: true);
    }

    [RelayCommand]
    private async Task LimpiarFiltrosAsync(CancellationToken ct)
    {
        if (IsBusy) return;
        await CancelarFiltroAutomaticoAsync();
        _restableciendoFiltros = true;
        try
        {
            Busqueda = null;
            EstadoFiltro = "Todos";
        }
        finally
        {
            _restableciendoFiltros = false;
        }
        await CargarSociosAsync(1, ct, aplicarFiltros: true);
    }

    [RelayCommand]
    private async Task NextPageAsync(CancellationToken ct)
    {
        await GoToPageAsync(PaginaActual + 1, ct);
    }

    [RelayCommand]
    private async Task PreviousPageAsync(CancellationToken ct)
    {
        await GoToPageAsync(PaginaActual - 1, ct);
    }

    [RelayCommand]
    private async Task GoToPageAsync(int pagina, CancellationToken ct)
    {
        if (pagina < 1 || pagina > TotalPaginas || pagina == PaginaActual)
        {
            return;
        }

        await CargarSociosAsync(pagina, ct);
    }

    [RelayCommand(CanExecute = nameof(PuedeVerFicha))]
    private void VerFicha()
    {
        if (_abriendoFicha) return;
        if (Seleccionado is null)
        {
            _navigationStore.MostrarError("Elija un socio de la lista.");
            return;
        }

        // El evento de doble clic puede quedar encolado más de una vez. La pantalla
        // actual se abandona tras esta navegación, así que una sola apertura basta.
        _abriendoFicha = true;
        VerFichaCommand.NotifyCanExecuteChanged();
        var padron = new SociosPadronContext(_busquedaAplicada, _estadoAplicado, PaginaActual,
            ColumnaOrden, OrdenAscendente, Seleccionado.Id, _sesion.Version);
        _navigationStore.SolicitarNavegacion(Rutas.FichaSocio, new SocioFichaContext(Seleccionado.Id, 0, padron));
    }

    public bool PuedeRegistrarSocio => PermisosPorRuta.PuedeNavegar(Rutas.RegistrarSocio, _sesion.Tiene);

    [RelayCommand]
    private void NuevoSocio()
    {
        if (!TokenVida.IsCancellationRequested && PuedeRegistrarSocio)
            _navigationStore.SolicitarNavegacion(Rutas.RegistrarSocio);
    }

    [RelayCommand]
    private void OrdenarPor(string columna)
    {
        if (ColumnaOrden == columna)
        {
            OrdenAscendente = !OrdenAscendente;
        }
        else
        {
            ColumnaOrden = columna;
            OrdenAscendente = true;
        }

        AplicarOrden();
    }

    private void AplicarOrden()
    {
        // Alcance página: el servidor (ListarClientes) no expone orden y
        // Application es solo lectura, así que se ordena la página cargada.
        if (ColumnaOrden is null)
        {
            return;
        }

        Func<ClienteDto, string> clave = ColumnaOrden switch
        {
            nameof(ClienteDto.NumeroCliente) => s => s.NumeroCliente,
            nameof(ClienteDto.NumeroDocumento) => s => s.NumeroDocumento,
            _ => s => s.NombreCompleto,
        };
        var ordenados = OrdenAscendente
            ? Socios.OrderBy(clave).ToList()
            : Socios.OrderByDescending(clave).ToList();
        var seleccionado = Seleccionado;
        Socios.Clear();
        foreach (var s in ordenados)
        {
            Socios.Add(s);
        }
        Seleccionado = seleccionado;
    }

    private async Task CargarSociosAsync(int pagina, CancellationToken ct, bool aplicarFiltros = false,
        bool actualizarResumen = false, Guid? seleccionarSocio = null)
    {
        if (IsBusy) return;
        // La paginación conserva los filtros que generaron los resultados visibles.
        var busqueda = aplicarFiltros ? NormalizarBusqueda(Busqueda) : _busquedaAplicada;
        var estado = aplicarFiltros ? EstadoFiltro : _estadoAplicado;
        await EjecutarOperacionAsync(async () =>
        {
            string? filtroEstado = estado == "Todos" ? null : estado;
            var r = await EnviarAsync(new ListarClientes(busqueda, filtroEstado, pagina, TamanoPagina), ct);
            if (seleccionarSocio.HasValue && r.EsExitoso && pagina > Math.Max(1, r.Valor.TotalPaginas))
            {
                var ultimaPagina = Math.Max(1, r.Valor.TotalPaginas);
                r = await EnviarAsync(new ListarClientes(busqueda, filtroEstado, ultimaPagina, TamanoPagina), ct);
            }
            if (!r.EsExitoso)
            {
                Seleccionado = null;
                _consultaFallida = true;
                NotificarEstadoConsulta();
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            Seleccionado = null;
            Socios.Clear();
            foreach (var s in r.Valor.Items)
            {
                Socios.Add(s);
            }

            _consultaCargada = true;
            _consultaFallida = false;
            _busquedaAplicada = busqueda;
            _estadoAplicado = estado;
            PaginaActual = r.Valor.Pagina;
            TotalRegistros = r.Valor.Total;
            TotalPaginas = r.Valor.TotalPaginas > 0 ? r.Valor.TotalPaginas : 1;
            AplicarOrden();
            if (seleccionarSocio is Guid socioId)
                Seleccionado = Socios.FirstOrDefault(s => s.Id == socioId);
            NotificarEstadoConsulta();

            if (actualizarResumen)
            {
                try
                {
                    var resumen = await ConsultarResumenAsync(ct);
                    PublicarResumen(resumen);
                    ResumenNoDisponible = resumen is null;
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    // Un fallo del resumen no debe impedir consultar el padrón.
                    System.Diagnostics.Trace.TraceWarning($"[SociosListViewModel] Error al consultar resumen de socios: {ex}");
                    PublicarResumen(null);
                    ResumenNoDisponible = true;
                }
            }
        }, ex =>
        {
            Seleccionado = null;
            _consultaFallida = true;
            NotificarEstadoConsulta();
            _navigationStore.MostrarErrorInesperado(ex);
        });
    }
}
