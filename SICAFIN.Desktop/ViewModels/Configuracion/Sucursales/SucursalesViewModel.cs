using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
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
public sealed partial class SucursalesViewModel : ViewModelBase, IBusyState
{
    private readonly IMediator _mediador = null!;
    private readonly SesionActual _sesion = null!;
    private NavigationStore? _navigationStore;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBusy))]
    private bool _ocupado;

    public bool IsBusy => Ocupado;

    [ObservableProperty]
    private string _busyMessage = "Cargando sucursales...";

    public ObservableCollection<FilaSucursal> Sucursales { get; } = [];

    [ObservableProperty] private string _nuevaNombre = string.Empty;
    [ObservableProperty] private string _nuevaCodigo = string.Empty;
    [ObservableProperty] private string? _nuevaCalle;
    [ObservableProperty] private string? _nuevaCiudad;
    [ObservableProperty] private string? _nuevaProvincia;
    [ObservableProperty] private Guid? _nuevaPadreId;

    [ObservableProperty] private Guid _subordinarSucursalId;
    [ObservableProperty] private Guid? _subordinarPadreId;

    public SucursalesViewModel(IMediator mediador, SesionActual sesion)
    {
        _mediador = mediador;
        _sesion = sesion;
        _ = CargarAsync(CancellationToken.None);
    }

    public SucursalesViewModel() : this(
        App.Servicios != null ? App.Servicios.GetService<IMediator>()! : null!,
        App.Servicios != null ? App.Servicios.GetService<SesionActual>()! : null!) { }

    public void SetNavigationStore(NavigationStore navigationStore)
    {
        _navigationStore = navigationStore;
    }

    private string UsuarioActual() => _sesion?.UsuarioId ?? "admin";

    [RelayCommand]
    private async Task RefrescarAsync(CancellationToken ct)
    {
        await CargarAsync(ct);
    }

    [RelayCommand]
    private async Task CrearAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(NuevaNombre) || string.IsNullOrWhiteSpace(NuevaCodigo))
        {
            _navigationStore?.ShowError("Nombre y código de la agencia son obligatorios.");
            return;
        }

        try
        {
            Ocupado = true;
            BusyMessage = "Creando agencia...";
            var r = await _mediador.Send(new CrearSucursal(
                NuevaNombre.Trim(), NuevaCodigo.Trim(), UsuarioActual(),
                string.IsNullOrWhiteSpace(NuevaCalle) ? null : NuevaCalle.Trim(),
                null,
                string.IsNullOrWhiteSpace(NuevaCiudad) ? null : NuevaCiudad.Trim(),
                string.IsNullOrWhiteSpace(NuevaProvincia) ? null : NuevaProvincia.Trim(),
                NuevaPadreId is null || NuevaPadreId == Guid.Empty ? null : NuevaPadreId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess($"Agencia {NuevaNombre.Trim()} creada.");
            NuevaNombre = string.Empty;
            NuevaCodigo = string.Empty;
            NuevaCalle = null;
            NuevaCiudad = null;
            NuevaProvincia = null;
            NuevaPadreId = null;
            await CargarAsync(ct);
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

    [RelayCommand]
    private async Task SubordinarAsync(CancellationToken ct)
    {
        if (SubordinarSucursalId == Guid.Empty)
        {
            _navigationStore?.ShowError("Seleccione la agencia a subordinar.");
            return;
        }

        try
        {
            Ocupado = true;
            BusyMessage = "Actualizando jerarquía...";
            var r = await _mediador.Send(new SubordinarSucursal(
                SubordinarSucursalId,
                SubordinarPadreId is null || SubordinarPadreId == Guid.Empty ? null : SubordinarPadreId,
                UsuarioActual()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess("Jerarquía de la agencia actualizada.");
            await CargarAsync(ct);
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

    private async Task CargarAsync(CancellationToken ct)
    {
        try
        {
            Ocupado = true;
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
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
            }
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

/// <summary>Sucursal con el nombre del padre resuelto para la tabla.</summary>
public sealed record FilaSucursal(SucursalDto Sucursal, string Jerarquia);
