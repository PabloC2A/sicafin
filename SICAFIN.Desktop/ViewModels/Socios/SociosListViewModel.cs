using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Windows.Input;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Domain.Clientes;
using SICAFIN.Desktop.Navigation;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;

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
    public int ShowingFrom => TotalRegistros == 0 ? 0 : ((PaginaActual - 1) * TamanoPagina) + 1;
    public int ShowingTo => Math.Min(PaginaActual * TamanoPagina, TotalRegistros);
    public int TotalItems => TotalRegistros;
    public bool MostrarVacio => TotalRegistros == 0;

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
        PaginaActual = 1;
        await CargarSociosAsync(ct);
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

        PaginaActual = pagina;
        await CargarSociosAsync(ct);
    }

    [RelayCommand]
    private void VerFicha()
    {
        if (Seleccionado is null)
        {
            _navigationStore.ShowError("Elija un socio de la lista.");
            return;
        }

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
        Socios.Clear();
        foreach (var s in ordenados)
        {
            Socios.Add(s);
        }
    }

    private async Task CargarSociosAsync(CancellationToken ct)
    {
        await EjecutarOperacionAsync(async () =>
        {
            string? filtroEstado = EstadoFiltro == "Todos" ? null : EstadoFiltro;
            var r = await _mediador.Send(new ListarClientes(Busqueda, filtroEstado, PaginaActual, TamanoPagina), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            Socios.Clear();
            foreach (var s in r.Valor.Items)
            {
                Socios.Add(s);
            }

            TotalRegistros = r.Valor.Total;
            TotalPaginas = r.Valor.TotalPaginas > 0 ? r.Valor.TotalPaginas : 1;
            AplicarOrden();
        }, _navigationStore.MostrarErrorInesperado);
    }
}
