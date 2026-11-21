using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Messages;
using SICAFIN.Desktop.Presentation.Pagination;

namespace SICAFIN.Desktop.ViewModels.Dialogs;

/// <summary>
/// Diálogo modal corporativo para buscar y seleccionar socios desde cualquier módulo.
/// </summary>
public sealed partial class SocioSelectorDialogViewModel : PagedViewModelBase<ClienteDto>
{
    private readonly IMediator _mediador;
    private readonly NavigationStore _navigationStore;
    private readonly Action<ClienteDto> _onSelected;
    private readonly ObservableCollection<ClienteDto> _socios = [];

    public bool MostrarVacio => !IsBusy && string.IsNullOrWhiteSpace(ErrorMessage) && TotalItems == 0;
    public bool TieneResultados => TotalItems > 0;
    public string TituloVacio => string.IsNullOrWhiteSpace(SearchText) ? "No hay socios en la lista" : "Sin coincidencias en la lista";

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName == nameof(SearchText)) SelectedSocio = null;
        if (e.PropertyName == nameof(TotalItems)) OnPropertyChanged(nameof(TieneResultados));
        if (e.PropertyName is nameof(IsBusy) or nameof(SelectedSocio)) SeleccionarCommand.NotifyCanExecuteChanged();
        if (e.PropertyName is nameof(IsBusy) or nameof(TotalItems) or nameof(ErrorMessage) or nameof(SearchText))
        {
            OnPropertyChanged(nameof(MostrarVacio));
            OnPropertyChanged(nameof(TituloVacio));
        }
    }

    [ObservableProperty]
    private ClienteDto? _selectedSocio;

    [ObservableProperty]
    private string _errorMessage = string.Empty;

    public SocioSelectorDialogViewModel(
        IMediator mediador,
        NavigationStore navigationStore,
        Action<ClienteDto> onSelected,
        string? initialSearch = null)
    {
        BusyMessage = "Cargando socios...";
        _mediador = mediador;
        _navigationStore = navigationStore;
        _onSelected = onSelected;
        SearchText = initialSearch?.Trim() ?? string.Empty;
        ItemsPerPage = 6;
        IniciarCarga(CargarAsync, _navigationStore.MostrarErrorInesperado);
    }

    protected override IEnumerable<ClienteDto> FilterItems(string search)
    {
        if (string.IsNullOrWhiteSpace(search))
        {
            return _socios;
        }

        var filtro = search.Trim();
        return _socios.Where(c =>
            c.NumeroCliente.Contains(filtro, StringComparison.OrdinalIgnoreCase) ||
            c.NumeroDocumento.Contains(filtro, StringComparison.OrdinalIgnoreCase) ||
            c.Nombres.Contains(filtro, StringComparison.OrdinalIgnoreCase) ||
            c.Apellidos.Contains(filtro, StringComparison.OrdinalIgnoreCase) ||
            c.NombreCompleto.Contains(filtro, StringComparison.OrdinalIgnoreCase));
    }

    [RelayCommand]
    private async Task CargarAsync(CancellationToken ct)
    {
        if (IsBusy || TokenVida.IsCancellationRequested) return;
        using var ligada = CancellationTokenSource.CreateLinkedTokenSource(ct, TokenVida);
        ct = ligada.Token;
        SelectedSocio = null;

        await EjecutarOperacionAsync(async () =>
        {
            ErrorMessage = string.Empty;

            // ListarClientes limita cada consulta a 100. El selector filtra localmente,
            // por lo que necesita completar todas las páginas antes de publicar la lista.
            var primera = await _mediador.Send(new ListarClientes(Pagina: 1, TamanoPagina: 100), ct);
            ct.ThrowIfCancellationRequested();
            if (!primera.EsExitoso)
            {
                ErrorMessage = MensajesError.Unir(primera.Errores);
                return;
            }

            var sociosCompletos = new List<ClienteDto>(primera.Valor.Items);
            for (var pagina = 2; pagina <= primera.Valor.TotalPaginas; pagina++)
            {
                var siguiente = await _mediador.Send(new ListarClientes(Pagina: pagina, TamanoPagina: 100), ct);
                ct.ThrowIfCancellationRequested();
                if (!siguiente.EsExitoso)
                {
                    ErrorMessage = MensajesError.Unir(siguiente.Errores);
                    return;
                }
                if (siguiente.Valor.Pagina != pagina || siguiente.Valor.Total != primera.Valor.Total)
                {
                    ErrorMessage = "El padrón cambió durante la consulta. Recargue la lista para intentarlo de nuevo.";
                    return;
                }
                sociosCompletos.AddRange(siguiente.Valor.Items);
            }

            if (sociosCompletos.Count != primera.Valor.Total || sociosCompletos.Select(s => s.Id).Distinct().Count() != primera.Valor.Total)
            {
                ErrorMessage = "No se pudo completar la lista de socios. Recargue para intentarlo de nuevo.";
                return;
            }

            _socios.Clear();
            foreach (var item in sociosCompletos)
            {
                _socios.Add(item);
            }

            UpdatePagination();
        }, ex => ErrorMessage = _navigationStore.RegistrarErrorInesperado(ex), tragarCancelacion: true);
    }

    private bool PuedeSeleccionar(ClienteDto? socio) => !IsBusy && !TokenVida.IsCancellationRequested && string.IsNullOrWhiteSpace(ErrorMessage) && (socio ?? SelectedSocio) is not null;

    [RelayCommand(CanExecute = nameof(PuedeSeleccionar))]
    private void Seleccionar(ClienteDto? socio)
    {
        var elegido = socio ?? SelectedSocio;
        if (!PuedeSeleccionar(socio) || elegido is null) return;

        _navigationStore.CloseModal();
        _onSelected(elegido);
    }

    [RelayCommand]
    private void Cancelar() => _navigationStore.CloseModal();
}
