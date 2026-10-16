using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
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
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;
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
    private readonly IMediator _mediador;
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
    private CancellationTokenSource? _filtroAutomaticoCts;
    private bool _restableciendoFiltros;

    public bool MostrarVacio => !IsBusy && _consultaCargada && !_consultaFallida && TotalRegistros == 0;
    public bool MostrarResultados => !IsBusy && _consultaCargada && Socios.Count > 0;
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
        var cts = new CancellationTokenSource();
        _filtroAutomaticoCts = cts;
        _ = AplicarFiltroAutomaticoAsync(demoraMilisegundos, cts);
    }

    private async Task AplicarFiltroAutomaticoAsync(int demoraMilisegundos, CancellationTokenSource cts)
    {
        try
        {
            if (demoraMilisegundos > 0)
                await Task.Delay(demoraMilisegundos, cts.Token);
            while (IsBusy)
                await Task.Delay(50, cts.Token);
            if (!cts.IsCancellationRequested)
                await CargarSociosAsync(1, cts.Token, aplicarFiltros: true);
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested)
        {
            // Una entrada más reciente reemplazó esta búsqueda.
        }
    }

    private bool PuedeVerFicha() => Seleccionado is not null && !IsBusy && !_abriendoFicha;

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
    {
        BusyMessage = "Cargando lista de socios...";
        _mediador = mediador;
        _navigationStore = navigationStore;
        IniciarCarga(BuscarAsync, _navigationStore.MostrarErrorInesperado);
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

    [RelayCommand]
    private async Task BuscarAsync(CancellationToken ct)
    {
        _filtroAutomaticoCts?.Cancel();
        await CargarSociosAsync(1, ct, aplicarFiltros: true);
    }

    [RelayCommand]
    private async Task LimpiarFiltrosAsync(CancellationToken ct)
    {
        if (IsBusy) return;
        _filtroAutomaticoCts?.Cancel();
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
        _navigationStore.IrAFichaSocio(Seleccionado.Id);
    }

    [RelayCommand]
    private void NuevoSocio()
    {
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

    private async Task CargarSociosAsync(int pagina, CancellationToken ct, bool aplicarFiltros = false)
    {
        if (IsBusy) return;
        // La paginación conserva los filtros que generaron los resultados visibles.
        var busqueda = aplicarFiltros ? NormalizarBusqueda(Busqueda) : _busquedaAplicada;
        var estado = aplicarFiltros ? EstadoFiltro : _estadoAplicado;
        await EjecutarOperacionAsync(async () =>
        {
            string? filtroEstado = estado == "Todos" ? null : estado;
            var r = await _mediador.Send(new ListarClientes(busqueda, filtroEstado, pagina, TamanoPagina), ct);
            if (!r.EsExitoso)
            {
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
            NotificarEstadoConsulta();
        }, ex =>
        {
            _consultaFallida = true;
            NotificarEstadoConsulta();
            _navigationStore.MostrarErrorInesperado(ex);
        });
    }
}
