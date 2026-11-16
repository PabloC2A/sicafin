using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Productos.Dtos;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.Presentation.Pagination;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Configuracion.Productos;

/// <summary>
/// Módulo de Configuración — Catálogo de Productos Financieros.
/// Permite gestionar las líneas de crédito, productos de ahorro y certificados de aporte.
/// </summary>
public sealed partial class ProductosViewModel : ViewModelBase, IBusyState
{

    private Task<T> EnviarAsync<T>(IRequest<T> solicitud, CancellationToken ct)
    {
        var modal = _navigationStore.CurrentModalViewModel;
        var vigilarModal = modal is null || modal is ProductoDialogViewModel d && ReferenceEquals(d.Padre, this);
        return SolicitudVigente.EnviarAsync(
            _mediador, solicitud, _sesion,
            () => !vigilarModal || ReferenceEquals(modal, _navigationStore.CurrentModalViewModel), TokenVida, ct);
    }

    protected override void AlDesactivar()
    {
        EditorCredito.Desactivar();
        EditorAhorro.Desactivar();
        EditorAporte.Desactivar();
    }

    private void ConfirmarDesactivacionProducto(
        Func<string, SICAFIN.Application.Common.IComando<Guid>> crearComando,
        Func<CancellationToken, Task> recargar, string detalle, string exito)
    {
        if (!PuedeGestionarCargos || IsBusy || TokenVida.IsCancellationRequested) return;
        var usuario = _sesion.UsuarioId;
        _navigationStore.ConfirmarDesactivar("Desactivar producto", detalle,
            ConfirmacionVigente.Crear(_sesion, async ct =>
            {
                await EjecutarOperacionAsync(async () =>
                {
                    var resultado = await EnviarAsync(crearComando(usuario), ct);
                    if (!resultado.EsExitoso)
                    {
                        _navigationStore.MostrarErrores(resultado.Errores);
                        return;
                    }
                    _navigationStore.CloseModal();
                    _navigationStore.MostrarExito(exito);
                    await recargar(ct);
                }, _navigationStore.MostrarErrorInesperado, mensaje: "Desactivando producto...");
            }, () => PuedeGestionarCargos && !IsBusy, TokenVida));
    }

    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly NavigationStore _navigationStore;
    private readonly IDialogService _dialogos;

    public EditorProductoCreditoViewModel EditorCredito { get; }
    public EditorProductoAhorroViewModel EditorAhorro { get; }
    public EditorProductoAporteViewModel EditorAporte { get; }

    public new bool IsBusy => base.IsBusy || EditorCredito.IsBusy || EditorAhorro.IsBusy || EditorAporte.IsBusy;
    public new string BusyMessage => base.IsBusy ? base.BusyMessage
        : EditorCredito.IsBusy ? EditorCredito.BusyMessage
        : EditorAhorro.IsBusy ? EditorAhorro.BusyMessage : EditorAporte.BusyMessage;

    private void AlCambiarEstadoEditor(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(IsBusy) or nameof(BusyMessage))
        {
            OnPropertyChanged(nameof(IsBusy));
            OnPropertyChanged(nameof(BusyMessage));
        }
    }

    // --- Control de Pestañas (0 = Crédito, 1 = Ahorro, 2 = Aporte) ---
    [ObservableProperty]
    private int _selectedTabIndex;
    public bool EsCredito => SelectedTabIndex == 0;
    public bool EsAhorro => SelectedTabIndex == 1;
    public bool EsAporte => SelectedTabIndex == 2;
    public string TituloListado => EsCredito ? "Productos de crédito" : EsAhorro ? "Productos de ahorro" : "Productos de aporte";
    public string SubtituloListado => EsCredito
        ? "Tasas, montos y plazos que se aplican al solicitar un crédito"
        : EsAhorro
            ? "Tasas y saldos mínimos que se aplican al abrir una cuenta de ahorro"
            : "Valor y mínimo de certificados que se aplican al abrir una cuenta de aportes";
    public string BreadcrumbListado => "Inicio › Administración › Productos › " + (EsCredito ? "Créditos" : EsAhorro ? "Ahorros" : "Aportes");
    partial void OnSelectedTabIndexChanged(int value)
    {
        OnPropertyChanged(nameof(EsCredito)); OnPropertyChanged(nameof(EsAhorro)); OnPropertyChanged(nameof(EsAporte));
        OnPropertyChanged(nameof(TituloListado)); OnPropertyChanged(nameof(SubtituloListado)); OnPropertyChanged(nameof(BreadcrumbListado));
        NotificarPendientesVisibles();
    }
    [RelayCommand]
    private void NavegarRuta(string text) => _navigationStore.SolicitarNavegacion(text == "Inicio" ? Rutas.Inicio : text == "Administración" ? Rutas.Administracion : Rutas.Productos);

    // --- Estado de Alertas ---
    [ObservableProperty]
    private string? _error;

    [ObservableProperty]
    private string? _aviso;

    [ObservableProperty]
    private string _searchText = string.Empty;

    public PaginadorLista<ProductoCreditoDto> PaginadorCredito { get; } = new(8);
    public PaginadorLista<ProductoAhorroDto> PaginadorAhorro { get; } = new(8);
    public PaginadorLista<ProductoAporteDto> PaginadorAporte { get; } = new(8);

    public IEnumerable<ProductoCreditoDto> ProductosCreditoVisibles => FiltrarProducto(
        ProductosCredito, p => (p.Nombre, p.Descripcion));

    public IEnumerable<ProductoAhorroDto> ProductosAhorroVisibles => FiltrarProducto(
        ProductosAhorro, p => (p.Nombre, p.Descripcion));

    public IEnumerable<ProductoAporteDto> ProductosAporteVisibles => FiltrarProducto(
        ProductosAporte, p => (p.Nombre, p.Descripcion));

    private IEnumerable<T> FiltrarProducto<T>(IEnumerable<T> fuente, Func<T, (string Nombre, string? Descripcion)> campos)
    {
        if (string.IsNullOrWhiteSpace(SearchText))
        {
            return fuente;
        }

        var filtro = SearchText.Trim();
        return fuente.Where(p =>
        {
            var (nombre, descripcion) = campos(p);
            return nombre.Contains(filtro, StringComparison.OrdinalIgnoreCase) ||
                (descripcion ?? string.Empty).Contains(filtro, StringComparison.OrdinalIgnoreCase);
        });
    }

    public ProductosViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore, IDialogService dialogos)
    {
        base.BusyMessage = "Cargando catálogo de productos...";
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
        _dialogos = dialogos;
        EditorCredito = new(mediador, sesion, navigationStore, CargarCreditoYPendientesAsync);
        EditorAhorro = new(mediador, sesion, navigationStore, CargarAhorroYPendientesAsync);
        EditorAporte = new(mediador, sesion, navigationStore, CargarAporteYPendientesAsync);
        EditorCredito.PropertyChanged += AlCambiarEstadoEditor;
        EditorAhorro.PropertyChanged += AlCambiarEstadoEditor;
        EditorAporte.PropertyChanged += AlCambiarEstadoEditor;
        ProductosCredito.CollectionChanged += (_, _) => NotificarFiltro();
        ProductosAhorro.CollectionChanged += (_, _) => NotificarFiltro();
        ProductosAporte.CollectionChanged += (_, _) => NotificarFiltro();
        IniciarCarga(InicializarCatalogosProductosAsync, _navigationStore.MostrarErrorInesperado);
    }

    partial void OnSearchTextChanged(string value) => NotificarFiltro(true);

    private void NotificarFiltro(bool reiniciarPagina = false)
    {
        if (reiniciarPagina)
        {
            PaginadorCredito.GoToPageCommand.Execute(1);
            PaginadorAhorro.GoToPageCommand.Execute(1);
            PaginadorAporte.GoToPageCommand.Execute(1);
        }
        OnPropertyChanged(nameof(ProductosCreditoVisibles));
        OnPropertyChanged(nameof(ProductosAhorroVisibles));
        OnPropertyChanged(nameof(ProductosAporteVisibles));
        PaginadorCredito.EstablecerFuente(ProductosCreditoVisibles);
        PaginadorAhorro.EstablecerFuente(ProductosAhorroVisibles);
        PaginadorAporte.EstablecerFuente(ProductosAporteVisibles);
    }

    [RelayCommand]
    private void AplicarFiltro() => NotificarFiltro();

    [RelayCommand]
    private void LimpiarFiltros()
    {
        SearchText = string.Empty;
    }

    public void ActivarTab(int tabIndex)
    {
        if (SelectedTabIndex != tabIndex) SearchText = string.Empty;
        SelectedTabIndex = tabIndex;
        Error = null;
        Aviso = null;
    }

    private async Task InicializarCatalogosProductosAsync(CancellationToken ct)
    {
        var vida = TokenVida;
        var version = _sesion.Version;
        ErrorConsulta = null;
        await CargarProductosCreditoAsync(ct);
        if (vida.IsCancellationRequested || version != _sesion.Version || ct.IsCancellationRequested) return;
        await CargarProductosAhorroAsync(ct);
        if (vida.IsCancellationRequested || version != _sesion.Version || ct.IsCancellationRequested) return;
        await CargarProductosAporteAsync(ct);
        if (vida.IsCancellationRequested || version != _sesion.Version || ct.IsCancellationRequested) return;
        await CargarPendientesAsync(ct);
        if (vida.IsCancellationRequested || version != _sesion.Version || ct.IsCancellationRequested) return;
    }
}
