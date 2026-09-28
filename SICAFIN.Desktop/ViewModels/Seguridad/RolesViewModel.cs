using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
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
public sealed partial class RolesViewModel : ViewModelBase
{
    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly NavigationStore _navigationStore;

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

    /// <summary>Texto inline bajo la lista de permisos (validación de colección).</summary>
    public string? ErrorPermisos => ObtenerError("Permisos");

    public RolesViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore)
    {
        BusyMessage = "Cargando roles...";
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
        foreach (var permiso in Permisos)
        {
            permiso.PropertyChanged += AlCambiarPermiso;
        }

        IniciarCarga(CargarAsync, _navigationStore.MostrarErrorInesperado);
    }

    protected override void AlCambiarError(string propiedad)
    {
        OnPropertyChanged(nameof(ErrorPermisos));
    }

    private void AlCambiarPermiso(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PermisoOpcion.Seleccionado))
        {
            RevalidarSiTieneError("Permisos", ValidarPermisos);
            CrearRolCommand.NotifyCanExecuteChanged();
        }
    }

    partial void OnNombreRolChanged(string value)
    {
        RevalidarSiTieneError(nameof(NombreRol), ValidarNombre);
        CrearRolCommand.NotifyCanExecuteChanged();
    }

    private bool PuedeCrearRol() =>
        ObtenerError(nameof(NombreRol)) is null && ObtenerError("Permisos") is null;

    private bool ValidarNombre()
    {
        bool valido = !string.IsNullOrWhiteSpace(NombreRol);
        AsignarError(nameof(NombreRol), valido ? null : "El nombre del rol es obligatorio.");
        return valido;
    }

    private bool ValidarPermisos()
    {
        bool valido = Permisos.Any(p => p.Seleccionado);
        AsignarError("Permisos", valido ? null : "Marque al menos un permiso.");
        return valido;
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

    [RelayCommand(CanExecute = nameof(PuedeCrearRol))]
    private async Task CrearRolAsync(CancellationToken ct)
    {
        var elegidos = Permisos.Where(p => p.Seleccionado).Select(p => p.Nombre).ToList();

        bool valido = ValidarNombre();
        valido &= ValidarPermisos();
        if (!valido)
        {
            CrearRolCommand.NotifyCanExecuteChanged();
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = _sesion.UsuarioId;
            var r = await _mediador.Send(new CrearRol(
                NombreRol.Trim(),
                string.IsNullOrWhiteSpace(DescripcionRol) ? null : DescripcionRol.Trim(),
                elegidos, usuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.ShowSuccess($"Rol {NombreRol.Trim()} creado correctamente.");
            MostrarFormulario = false;
            NombreRol = string.Empty;
            DescripcionRol = null;
            foreach (var p in Permisos)
            {
                p.Seleccionado = false;
            }

            await CargarAsync(ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Creando rol...");
    }

    [RelayCommand]
    private async Task DesactivarRolAsync(CancellationToken ct)
    {
        if (RolSeleccionado is null)
        {
            _navigationStore.ShowError("Seleccione un rol.");
            return;
        }

        var id = RolSeleccionado.Id;
        var nombre = RolSeleccionado.Nombre;
        _navigationStore.ShowConfirmation(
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
        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new ListarRoles(), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            Roles.Clear();
            foreach (var x in r.Valor)
            {
                Roles.Add(x);
            }
        }, _navigationStore.MostrarErrorInesperado);
    }

    private async Task EjecutarDesactivarAsync(Guid id, string nombre, CancellationToken ct)
    {
        _navigationStore.CloseModal();

        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = _sesion.UsuarioId;
            var r = await _mediador.Send(new DesactivarRol(id, usuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.ShowSuccess($"Rol {nombre} desactivado.");
            await CargarAsync(ct);
        }, _navigationStore.MostrarErrorInesperado);
    }
}
