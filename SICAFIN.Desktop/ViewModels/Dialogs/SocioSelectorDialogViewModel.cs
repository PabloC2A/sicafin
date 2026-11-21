using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.Presentation.Messages;

namespace SICAFIN.Desktop.ViewModels.Dialogs;

public sealed partial class SocioSelectorDialogViewModel : ViewModelBase
{
    private readonly IMediator _mediador;
    private readonly NavigationStore _navigationStore;
    private readonly Action<SocioOperativoDto> _onSelected;
    private long _revision;
    private bool _inicializado;
    private int _paginaSolicitada = 1;
    [ObservableProperty] private string _searchText = string.Empty;
    [ObservableProperty] private int _currentPage = 1;
    [ObservableProperty] private int _totalPages = 1;
    [ObservableProperty] private int _totalItems;
    [ObservableProperty] private int _showingFrom;
    [ObservableProperty] private int _showingTo;
    [ObservableProperty] private ObservableCollection<SocioOperativoDto> _displayedItems = [];
    [ObservableProperty] private SocioOperativoDto? _selectedSocio;
    [ObservableProperty] private string _errorMessage = string.Empty;
    public bool MostrarVacio => !IsBusy && string.IsNullOrWhiteSpace(ErrorMessage) && TotalItems == 0;
    public bool TieneResultados => TotalItems > 0;
    public bool HayPaginaAnterior => CurrentPage > 1;
    public bool HayPaginaSiguiente => CurrentPage < TotalPages;
    public string TituloVacio => string.IsNullOrWhiteSpace(SearchText) ? "No hay socios en la lista" : "Sin coincidencias en la lista";

    public SocioSelectorDialogViewModel(IMediator mediador, NavigationStore navigationStore, Action<SocioOperativoDto> onSelected, string? initialSearch = null)
    {
        _mediador = mediador;
        _navigationStore = navigationStore;
        _onSelected = onSelected;
        SearchText = initialSearch?.Trim() ?? string.Empty;
        BusyMessage = "Cargando socios...";
        _inicializado = true;
        SolicitarCarga();
    }

    partial void OnSearchTextChanged(string value)
    {
        if (!_inicializado) return;
        _paginaSolicitada = 1;
        CurrentPage = 1;
        TotalPages = 1;
        TotalItems = 0;
        ShowingFrom = 0;
        ShowingTo = 0;
        DisplayedItems = [];
        SolicitarCarga(alEscribir: true);
    }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName is nameof(CurrentPage) or nameof(TotalPages))
        {
            OnPropertyChanged(nameof(HayPaginaAnterior));
            OnPropertyChanged(nameof(HayPaginaSiguiente));
        }
        if (e.PropertyName is nameof(IsBusy) or nameof(SelectedSocio) or nameof(ErrorMessage)) SeleccionarCommand.NotifyCanExecuteChanged();
        if (e.PropertyName is nameof(IsBusy) or nameof(TotalItems) or nameof(ErrorMessage) or nameof(SearchText))
        {
            OnPropertyChanged(nameof(MostrarVacio));
            OnPropertyChanged(nameof(TituloVacio));
            OnPropertyChanged(nameof(TieneResultados));
        }
    }

    private void SolicitarCarga(bool alEscribir = false) =>
        IniciarCarga(ct => CargarPaginaAsync(alEscribir, ct), _navigationStore.MostrarErrorInesperado);

    [RelayCommand]
    private Task CargarAsync(CancellationToken ct) => CargarPaginaAsync(alEscribir: false, ct);

    private async Task CargarPaginaAsync(bool alEscribir, CancellationToken ct)
    {
        using var vidaSolicitud = CancellationTokenSource.CreateLinkedTokenSource(ct, TokenVida);
        var token = vidaSolicitud.Token;
        if (token.IsCancellationRequested) return;

        var revision = Interlocked.Increment(ref _revision);
        var pagina = _paginaSolicitada;
        var busqueda = SearchText.Trim();
        SelectedSocio = null;
        ErrorMessage = string.Empty;
        bool Vigente() => revision == Volatile.Read(ref _revision) && !token.IsCancellationRequested;
        FinalizarOperacionCancelada();
        await EjecutarOperacionAsync(async () =>
        {
            if (alEscribir) await Task.Delay(TimeSpan.FromMilliseconds(250), token);
            var resultado = await _mediador.Send(new BuscarSociosOperativos(busqueda, pagina, 6), token);
            if (!Vigente()) return;
            if (!resultado.EsExitoso) { ErrorMessage = MensajesError.Unir(resultado.Errores); return; }
            var datos = resultado.Valor;
            _paginaSolicitada = datos.Pagina;
            CurrentPage = datos.Pagina;
            TotalPages = Math.Max(1, datos.TotalPaginas);
            TotalItems = datos.Total;
            DisplayedItems = new(datos.Items);
            ShowingFrom = datos.Items.Count == 0 ? 0 : (datos.Pagina - 1) * 6 + 1;
            ShowingTo = ShowingFrom == 0 ? 0 : ShowingFrom + datos.Items.Count - 1;
        }, ex => { if (Vigente()) ErrorMessage = _navigationStore.RegistrarErrorInesperado(ex); }, sigueVigente: Vigente);
    }
    [RelayCommand] private void NextPage() { if (!IsBusy && CurrentPage < TotalPages) { _paginaSolicitada = CurrentPage + 1; SolicitarCarga(); } }
    [RelayCommand] private void PreviousPage() { if (!IsBusy && CurrentPage > 1) { _paginaSolicitada = CurrentPage - 1; SolicitarCarga(); } }
    private bool PuedeSeleccionar(SocioOperativoDto? socio) => !IsBusy && !TokenVida.IsCancellationRequested && string.IsNullOrWhiteSpace(ErrorMessage) && (socio ?? SelectedSocio) is { } elegido && DisplayedItems.Contains(elegido);
    [RelayCommand(CanExecute = nameof(PuedeSeleccionar))]
    private void Seleccionar(SocioOperativoDto? socio)
    {
        var elegido = socio ?? SelectedSocio;
        if (!PuedeSeleccionar(socio) || elegido is null) return;
        _navigationStore.CloseModal();
        _onSelected(elegido);
    }
    [RelayCommand] private void Cancelar() => _navigationStore.CloseModal();
}
