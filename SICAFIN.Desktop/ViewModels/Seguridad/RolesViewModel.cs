using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Application.Seguridad.Consultas;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Desktop.Navigation;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SeguridadPermisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Desktop.ViewModels.Seguridad;

/// <summary>Opción marcable del catálogo de permisos para crear un rol.</summary>
public sealed partial class PermisoOpcion : ObservableObject
{
    public string Nombre { get; }

    [ObservableProperty]
    private bool _seleccionado;

    public PermisoOpcion(string nombre) => Nombre = nombre;
}

/// <summary>
/// Roles y matriz de permisos: creación con permisos y desactivación.
/// </summary>
public sealed partial class RolesViewModel : ViewModelBase, IBusyState
{
    private readonly IMediator _mediador = null!;
    private readonly SesionActual _sesion = null!;
    private NavigationStore? _navigationStore;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBusy))]
    private bool _ocupado;

    public bool IsBusy => Ocupado;

    [ObservableProperty]
    private string _busyMessage = "Cargando roles...";

    [ObservableProperty]
    private RolDto? _rolSeleccionado;

    [ObservableProperty]
    private bool _mostrarFormulario;

    [ObservableProperty]
    private string _nombreRol = string.Empty;

    [ObservableProperty]
    private string? _descripcionRol;

    public ObservableCollection<RolDto> Roles { get; } = [];
    public ObservableCollection<PermisoOpcion> Permisos { get; } =
        [.. SeguridadPermisos.Todos().Select(p => new PermisoOpcion(p))];

    public ObservableCollection<string> PermisosDelSeleccionado { get; } = [];

    public RolesViewModel(IMediator mediador, SesionActual sesion)
    {
        _mediador = mediador;
        _sesion = sesion;
        _ = CargarAsync(CancellationToken.None);
    }

    public RolesViewModel() : this(
        App.Servicios != null ? App.Servicios.GetService<IMediator>()! : null!,
        App.Servicios != null ? App.Servicios.GetService<SesionActual>()! : null!) { }

    public void SetNavigationStore(NavigationStore navigationStore)
    {
        _navigationStore = navigationStore;
    }

    partial void OnRolSeleccionadoChanged(RolDto? value)
    {
        PermisosDelSeleccionado.Clear();
        if (value != null)
        {
            foreach (var p in value.Permisos)
            {
                PermisosDelSeleccionado.Add(p);
            }
        }
    }

    [RelayCommand]
    private void AlternarFormulario()
    {
        MostrarFormulario = !MostrarFormulario;
        if (!MostrarFormulario)
        {
            NombreRol = string.Empty;
            DescripcionRol = null;
            foreach (var p in Permisos)
            {
                p.Seleccionado = false;
            }
        }
    }

    [RelayCommand]
    private async Task CrearRolAsync(CancellationToken ct)
    {
        var elegidos = Permisos.Where(p => p.Seleccionado).Select(p => p.Nombre).ToList();
        if (string.IsNullOrWhiteSpace(NombreRol))
        {
            _navigationStore?.ShowError("El nombre del rol es obligatorio.");
            return;
        }

        if (elegidos.Count == 0)
        {
            _navigationStore?.ShowError("Marque al menos un permiso.");
            return;
        }

        try
        {
            Ocupado = true;
            BusyMessage = "Creando rol...";
            var usuarioId = _sesion?.UsuarioId ?? "admin";
            var r = await _mediador.Send(new CrearRol(
                NombreRol.Trim(),
                string.IsNullOrWhiteSpace(DescripcionRol) ? null : DescripcionRol.Trim(),
                elegidos, usuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess($"Rol {NombreRol.Trim()} creado correctamente.");
            MostrarFormulario = false;
            NombreRol = string.Empty;
            DescripcionRol = null;
            foreach (var p in Permisos)
            {
                p.Seleccionado = false;
            }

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
    private async Task DesactivarRolAsync(CancellationToken ct)
    {
        if (RolSeleccionado is null)
        {
            _navigationStore?.ShowError("Seleccione un rol.");
            return;
        }

        var id = RolSeleccionado.Id;
        var nombre = RolSeleccionado.Nombre;
        _navigationStore?.ShowConfirmation(
            title: "Desactivar rol",
            message: $"¿Confirma desactivar el rol {nombre}? Los usuarios con este rol perderán sus permisos.",
            confirmText: "Desactivar",
            confirmCommand: new AsyncRelayCommand(async token => await EjecutarDesactivarAsync(id, nombre, token)),
            isDanger: true,
            details: [("Rol:", nombre)]);
        await Task.CompletedTask;
    }

    private async Task CargarAsync(CancellationToken ct)
    {
        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new ListarRoles(), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            Roles.Clear();
            foreach (var x in r.Valor)
            {
                Roles.Add(x);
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

    private async Task EjecutarDesactivarAsync(Guid id, string nombre, CancellationToken ct)
    {
        _navigationStore?.CloseModal();

        try
        {
            Ocupado = true;
            var usuarioId = _sesion?.UsuarioId ?? "admin";
            var r = await _mediador.Send(new DesactivarRol(id, usuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess($"Rol {nombre} desactivado.");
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
}
