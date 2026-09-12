using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Desktop.Navigation;
using SICAFIN.Desktop.Navigation.Services;

namespace SICAFIN.Desktop.ViewModels.Dialogs;

/// <summary>
/// Diálogo modal corporativo para buscar y seleccionar clientes desde cualquier módulo.
/// </summary>
public sealed partial class ClienteSelectorDialogViewModel : PagedViewModelBase<ClienteDto>, IBusyState
{
    private readonly IMediator _mediador;
    private readonly NavigationStore _navigationStore;
    private readonly Action<ClienteDto> _onSelected;
    private readonly ObservableCollection<ClienteDto> _allClientes = [];

    [ObservableProperty]
    private ClienteDto? _selectedCliente;

    [ObservableProperty]
    private string _errorMessage = string.Empty;

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private string _busyMessage = "Cargando clientes...";

    public ClienteSelectorDialogViewModel(
        IMediator mediador,
        NavigationStore navigationStore,
        Action<ClienteDto> onSelected,
        string? initialSearch = null)
    {
        _mediador = mediador;
        _navigationStore = navigationStore;
        _onSelected = onSelected;
        SearchText = initialSearch?.Trim() ?? string.Empty;
        ItemsPerPage = 6;
        _ = CargarAsync();
    }

    protected override IEnumerable<ClienteDto> FilterItems(string search)
    {
        if (string.IsNullOrWhiteSpace(search))
        {
            return _allClientes;
        }

        var filtro = search.Trim();
        return _allClientes.Where(c =>
            c.NumeroCliente.Contains(filtro, StringComparison.OrdinalIgnoreCase) ||
            c.NumeroDocumento.Contains(filtro, StringComparison.OrdinalIgnoreCase) ||
            c.Nombres.Contains(filtro, StringComparison.OrdinalIgnoreCase) ||
            c.Apellidos.Contains(filtro, StringComparison.OrdinalIgnoreCase) ||
            c.NombreCompleto.Contains(filtro, StringComparison.OrdinalIgnoreCase));
    }

    [RelayCommand]
    private async Task CargarAsync()
    {
        if (IsBusy) return;

        try
        {
            IsBusy = true;
            ErrorMessage = string.Empty;

            var r = await _mediador.Send(new ListarClientes(Busqueda: null, Estado: null, Pagina: 1, TamanoPagina: 200));
            if (!r.EsExitoso)
            {
                ErrorMessage = string.Join(" ", r.Errores.Select(e => e.Mensaje));
                return;
            }

            _allClientes.Clear();
            foreach (var item in r.Valor.Items)
            {
                _allClientes.Add(item);
            }

            UpdatePagination();
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void Seleccionar(ClienteDto? cliente)
    {
        var elegido = cliente ?? SelectedCliente;
        if (elegido is null) return;

        _onSelected(elegido);
        _navigationStore.CloseModal();
    }

    [RelayCommand]
    private void Cancelar() => _navigationStore.CloseModal();
}
