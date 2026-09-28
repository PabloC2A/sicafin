using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Desktop.Navigation;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Configuracion.Sucursales;

/// <summary>
/// Agencias y sucursales: creación y jerarquía matriz/subordinadas.
/// </summary>
public sealed partial class SucursalesViewModel : ViewModelBase
{
    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly NavigationStore _navigationStore;

    public ObservableCollection<FilaSucursal> Sucursales { get; } = [];

    [ObservableProperty] private string _nuevaNombre = string.Empty;
    [ObservableProperty] private string _nuevaCodigo = string.Empty;
    [ObservableProperty] private string? _nuevaCalle;
    [ObservableProperty] private string? _nuevaCiudad;
    [ObservableProperty] private string? _nuevaProvincia;
    [ObservableProperty] private Guid? _nuevaPadreId;

    [ObservableProperty] private Guid _subordinarSucursalId;
    [ObservableProperty] private Guid? _subordinarPadreId;

    public SucursalesViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore)
    {
        BusyMessage = "Cargando sucursales...";
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
        IniciarCarga(CargarAsync, _navigationStore.MostrarErrorInesperado);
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
            var r = await _mediador.Send(new CrearSucursal(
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

            _navigationStore.ShowSuccess($"Agencia {NuevaNombre.Trim()} creada.");
            NuevaNombre = string.Empty;
            NuevaCodigo = string.Empty;
            NuevaCalle = null;
            NuevaCiudad = null;
            NuevaProvincia = null;
            NuevaPadreId = null;
            await CargarAsync(ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Creando agencia...");
    }

    [RelayCommand]
    private async Task SubordinarAsync(CancellationToken ct)
    {
        if (SubordinarSucursalId == Guid.Empty)
        {
            _navigationStore.ShowError("Seleccione la agencia a subordinar.");
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new SubordinarSucursal(
                SubordinarSucursalId,
                SubordinarPadreId is null || SubordinarPadreId == Guid.Empty ? null : SubordinarPadreId,
                UsuarioActual()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.ShowSuccess("Jerarquía de la agencia actualizada.");
            await CargarAsync(ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Actualizando jerarquía...");
    }

    private async Task CargarAsync(CancellationToken ct)
    {
        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new ListarSucursales(), ct);
            Sucursales.Clear();
            if (r.EsExitoso)
            {
                var nombres = r.Valor.ToDictionary(s => s.Id, s => s.Nombre);
                foreach (var s in r.Valor)
                {
                    var padre = s.PadreId.HasValue && nombres.TryGetValue(s.PadreId.Value, out var n) ? n : null;
                    Sucursales.Add(new FilaSucursal(s, s.EsMatriz ? "Matriz" : padre ?? "—"));
                }
            }
            else
            {
                _navigationStore.MostrarErrores(r.Errores);
            }
        }, _navigationStore.MostrarErrorInesperado);
    }
}

/// <summary>Sucursal con el nombre del padre resuelto para la tabla.</summary>
public sealed record FilaSucursal(SucursalDto Sucursal, string Jerarquia);
