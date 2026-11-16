using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.Presentation.Pagination;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Configuracion.Sucursales;

/// <summary>
/// Agencias y sucursales: creación y jerarquía matriz/subordinadas.
/// </summary>
public sealed partial class SucursalesViewModel : ViewModelBase
{

    private Task<T> EnviarAsync<T>(IRequest<T> solicitud, CancellationToken ct)
    {
        var modal = _navigationStore.CurrentModalViewModel;
        var vigilarModal = modal is null || modal is SucursalDialogViewModel d && ReferenceEquals(d.Padre, this);
        return SolicitudVigente.EnviarAsync(
            _mediador, solicitud, _sesion,
            () => !vigilarModal || ReferenceEquals(modal, _navigationStore.CurrentModalViewModel), TokenVida, ct);
    }

    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly NavigationStore _navigationStore;
    private readonly IDialogService _dialogos;

    public ObservableCollection<FilaSucursal> Sucursales { get; } = [];

    [ObservableProperty]
    private string _searchText = string.Empty;

    public PaginadorLista<FilaSucursal> PaginadorSucursales { get; } = new(8);

    public IEnumerable<FilaSucursal> SucursalesVisibles => string.IsNullOrWhiteSpace(SearchText)
        ? Sucursales
        : Sucursales.Where(f =>
            f.Sucursal.Codigo.Contains(SearchText.Trim(), StringComparison.OrdinalIgnoreCase) ||
            f.Sucursal.Nombre.Contains(SearchText.Trim(), StringComparison.OrdinalIgnoreCase) ||
            (f.Sucursal.Ciudad ?? string.Empty).Contains(SearchText.Trim(), StringComparison.OrdinalIgnoreCase) ||
            f.Jerarquia.Contains(SearchText.Trim(), StringComparison.OrdinalIgnoreCase));

    [ObservableProperty] private string _nuevaNombre = string.Empty;
    [ObservableProperty] private string _nuevaCodigo = string.Empty;
    [ObservableProperty] private string? _nuevaCalle;
    [ObservableProperty] private string? _nuevaCiudad;
    [ObservableProperty] private string? _nuevaProvincia;
    [ObservableProperty] private Guid? _nuevaPadreId;

    [ObservableProperty] private Guid _subordinarSucursalId;
    [ObservableProperty] private Guid? _subordinarPadreId;

    public SucursalesViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore, IDialogService dialogos)
    {
        BusyMessage = "Cargando sucursales...";
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
        _dialogos = dialogos;
        Sucursales.CollectionChanged += (_, _) => NotificarLista();
        IniciarCarga(CargarAsync, _navigationStore.MostrarErrorInesperado);
    }

    private void NotificarLista()
    {
        OnPropertyChanged(nameof(SucursalesVisibles));
        PaginadorSucursales.RefrescarFuente(SucursalesVisibles);
    }

    partial void OnSearchTextChanged(string value) => NotificarLista();

    [RelayCommand]
    private void AplicarFiltro()
    {
        NotificarLista();
    }

    [RelayCommand]
    private void LimpiarFiltros()
    {
        SearchText = string.Empty;
    }

    partial void OnNuevaNombreChanged(string value)
    {
        RevalidarSiTieneError(nameof(NuevaNombre), ValidarNueva);
        CrearCommand.NotifyCanExecuteChanged();
    }

    partial void OnNuevaCodigoChanged(string value)
    {
        RevalidarSiTieneError(nameof(NuevaCodigo), ValidarNueva);
        CrearCommand.NotifyCanExecuteChanged();
    }

    private bool PuedeCrear() =>
        ObtenerError(nameof(NuevaNombre)) is null
        && ObtenerError(nameof(NuevaCodigo)) is null;

    private bool ValidarNueva()
    {
        bool valido = ValidarRequerido(NuevaNombre, nameof(NuevaNombre), "nombre");
        valido &= ValidarRequerido(NuevaCodigo, nameof(NuevaCodigo), "código");
        return valido;
    }

    private string UsuarioActual() => _sesion.UsuarioId;

    [RelayCommand]
    private async Task RefrescarAsync(CancellationToken ct)
    {
        await CargarAsync(ct);
    }

    [RelayCommand]
    private void AbrirCrear()
    {
        _dialogos.MostrarDialogoSucursal(
            this, "Nueva sucursal", "Datos de la sucursal y su superior (opcional).",
            ModoDialogoSucursal.Crear, CrearCommand, CancelarDialogoCommand, "Crear sucursal");
    }

    [RelayCommand]
    private void AbrirJerarquia()
    {
        _dialogos.MostrarDialogoSucursal(
            this, "Cambiar jerarquía", "Ubica una sucursal bajo otra.",
            ModoDialogoSucursal.Jerarquia, SubordinarCommand, CancelarDialogoCommand, "Aplicar");
    }

    [RelayCommand]
    private void CancelarDialogo()
    {
        _navigationStore.CloseModal();
    }

    [RelayCommand(CanExecute = nameof(PuedeCrear))]
    private async Task CrearAsync(CancellationToken ct)
    {
        if (!ValidarNueva())
        {
            CrearCommand.NotifyCanExecuteChanged();
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            var r = await EnviarAsync(new CrearSucursal(
                NuevaNombre.Trim(), NuevaCodigo.Trim(), UsuarioActual(),
                string.IsNullOrWhiteSpace(NuevaCalle) ? null : NuevaCalle.Trim(),
                null,
                string.IsNullOrWhiteSpace(NuevaCiudad) ? null : NuevaCiudad.Trim(),
                string.IsNullOrWhiteSpace(NuevaProvincia) ? null : NuevaProvincia.Trim(),
                NuevaPadreId is null || NuevaPadreId == Guid.Empty ? null : NuevaPadreId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.MostrarExito($"Sucursal {NuevaNombre.Trim()} creada.");
            NuevaNombre = string.Empty;
            NuevaCodigo = string.Empty;
            NuevaCalle = null;
            NuevaCiudad = null;
            NuevaProvincia = null;
            NuevaPadreId = null;
            _navigationStore.CloseModal();
            await CargarAsync(ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Creando sucursal...");
    }

    [RelayCommand]
    private async Task SubordinarAsync(CancellationToken ct)
    {
        if (SubordinarSucursalId == Guid.Empty)
        {
            _navigationStore.MostrarError("Elija la sucursal secundaria.");
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            var r = await EnviarAsync(new SubordinarSucursal(
                SubordinarSucursalId,
                SubordinarPadreId is null || SubordinarPadreId == Guid.Empty ? null : SubordinarPadreId,
                UsuarioActual()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.MostrarExito("Jerarquía de la sucursal actualizada.");
            SubordinarSucursalId = Guid.Empty;
            SubordinarPadreId = null;
            _navigationStore.CloseModal();
            await CargarAsync(ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Actualizando jerarquía...");
    }

    private async Task CargarAsync(CancellationToken ct)
    {
        var vida = TokenVida;
        var version = _sesion.Version;
        var pagina = PaginadorSucursales.CurrentPage;
        ErrorConsulta = null;
        await EjecutarOperacionAsync(async () =>
        {
            var r = await EnviarAsync(new ListarSucursales(), ct);
            if (r.EsExitoso)
            {
                Sucursales.Clear();
                var nombres = r.Valor.ToDictionary(s => s.Id, s => s.Nombre);
                foreach (var s in r.Valor)
                {
                    var padre = s.PadreId.HasValue && nombres.TryGetValue(s.PadreId.Value, out var n) ? n : null;
                    Sucursales.Add(new FilaSucursal(s, s.EsMatriz ? "Principal" : padre ?? "—"));
                }
            }
            else
            {
                ErrorConsulta = "No se pudieron actualizar las sucursales. Intente de nuevo.";
                _navigationStore.MostrarErrores(r.Errores);
            }
        }, ex => { ErrorConsulta = "No se pudieron actualizar las sucursales. Intente de nuevo."; _navigationStore.MostrarErrorInesperado(ex); });
        if (!vida.IsCancellationRequested && !ct.IsCancellationRequested && version == _sesion.Version)
            PaginadorSucursales.GoToPageCommand.Execute(Math.Min(pagina, PaginadorSucursales.TotalPaginas));
    }
}

/// <summary>Sucursal con el nombre del padre resuelto para la tabla.</summary>
public sealed record FilaSucursal(SucursalDto Sucursal, string Jerarquia);
