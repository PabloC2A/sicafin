using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Desktop.Navigation;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Socios;

/// <summary>
/// Padrón de socios: búsqueda, filtro por estado y paginación servidor
/// (equivale a clients.component de Mifos). Habla solo con Application.
/// </summary>
public sealed partial class SociosListViewModel : ViewModelBase, IBusyState
{
    private readonly IMediator _mediador = null!;
    private NavigationStore? _navigationStore;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBusy))]
    private bool _ocupado;

    public bool IsBusy => Ocupado;

    [ObservableProperty]
    private string _busyMessage = "Cargando padrón de socios...";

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
    private int _tamanoPagina = 12;

    public ObservableCollection<ClienteDto> Socios { get; } = [];
    public string[] EstadosFiltro { get; } = ["Todos", "Pendiente", "Aprobado", "Rechazado", "Suspendido"];

    public int ShowingFrom => TotalRegistros == 0 ? 0 : ((PaginaActual - 1) * TamanoPagina) + 1;
    public int ShowingTo => Math.Min(PaginaActual * TamanoPagina, TotalRegistros);
    public int TotalItems => TotalRegistros;
    public bool MostrarVacio => TotalRegistros == 0;

    public IEnumerable<int> PageNumbers
    {
        get
        {
            var fin = Math.Min(TotalPaginas, Math.Max(PaginaActual + 2, 5));
            var inicio = Math.Max(1, fin - 4);
            return Enumerable.Range(inicio, fin - inicio + 1);
        }
    }

    public SociosListViewModel(IMediator mediador, SesionActual sesion)
    {
        _mediador = mediador;
        if (_mediador != null)
        {
            _ = BuscarAsync(CancellationToken.None);
        }
    }

    public SociosListViewModel() : this(
        App.Servicios != null ? App.Servicios.GetService<IMediator>()! : null!,
        App.Servicios != null ? App.Servicios.GetService<SesionActual>()! : null!) { }

    public void SetNavigationStore(NavigationStore navigationStore)
    {
        _navigationStore = navigationStore;
    }

    partial void OnPaginaActualChanged(int value)
    {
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
            _navigationStore?.ShowError("Seleccione un socio del padrón.");
            return;
        }

        _navigationStore?.SolicitarNavegacion("FichaSocio", Seleccionado.Id);
    }

    [RelayCommand]
    private void NuevoSocio()
    {
        _navigationStore?.SolicitarNavegacion("RegistrarSocio");
    }

    private async Task CargarSociosAsync(CancellationToken ct)
    {
        try
        {
            Ocupado = true;
            string? filtroEstado = EstadoFiltro == "Todos" ? null : EstadoFiltro;
            var r = await _mediador.Send(new ListarClientes(Busqueda, filtroEstado, PaginaActual, TamanoPagina), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            Socios.Clear();
            foreach (var s in r.Valor.Items)
            {
                Socios.Add(s);
            }

            TotalRegistros = r.Valor.Total;
            TotalPaginas = r.Valor.TotalPaginas > 0 ? r.Valor.TotalPaginas : 1;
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
