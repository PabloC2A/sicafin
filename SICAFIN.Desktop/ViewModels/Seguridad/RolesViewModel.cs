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

/// <summary>Permisos de un módulo (clientes, caja, ...) con conteo y colapso.</summary>
public sealed partial class GrupoPermisos : ObservableObject
{
    public string Nombre { get; }

    public ObservableCollection<PermisoOpcion> Opciones { get; } = [];

    [ObservableProperty]
    private bool _expandido = true;

    public string Resumen => $"{Opciones.Count(o => o.Seleccionado)} de {Opciones.Count}";

    public GrupoPermisos(string nombre) => Nombre = nombre;

    public void NotificarResumen() => OnPropertyChanged(nameof(Resumen));
}

/// <summary>Permisos concedidos de un módulo, para la ficha del rol.</summary>
public sealed record GrupoPermisosVista(string Nombre, IReadOnlyList<string> Items);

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

    public ObservableCollection<GrupoPermisos> GruposPermisos { get; } = [];

    public ObservableCollection<string> PermisosDelSeleccionado { get; } = [];

    public ObservableCollection<GrupoPermisosVista> GruposDelSeleccionado { get; } = [];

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

        foreach (var grupo in Permisos
                     .GroupBy(p => p.Nombre.Split('.')[0])
                     .OrderBy(g => NombreModulo(g.Key)))
        {
            var vista = new GrupoPermisos(NombreModulo(grupo.Key));
            foreach (var permiso in grupo.OrderBy(p => p.Nombre))
            {
                vista.Opciones.Add(permiso);
                permiso.PropertyChanged += (_, e) =>
                {
                    if (e.PropertyName == nameof(PermisoOpcion.Seleccionado))
                    {
                        vista.NotificarResumen();
                    }
                };
            }

            GruposPermisos.Add(vista);
        }

        IniciarCarga(CargarAsync, _navigationStore.MostrarErrorInesperado);
    }

    private static string NombreModulo(string prefijo) => prefijo.ToLowerInvariant() switch
    {
        "clientes" => "Socios",
        "ahorros" => "Ahorros",
        "aportes" => "Aportes",
        "creditos" => "Créditos",
        "caja" => "Caja",
        "contabilidad" => "Contabilidad",
        "reportes" => "Reportes",
        "admin" => "Administración",
        "catalogos" => "Catálogos",
        _ => prefijo,
    };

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
        AsignarError(nameof(NombreRol), valido ? null : "Escriba el nombre del rol.");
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
        GruposDelSeleccionado.Clear();
        if (value != null)
        {
            foreach (var p in value.Permisos)
            {
                PermisosDelSeleccionado.Add(p);
            }

            foreach (var grupo in value.Permisos
                         .GroupBy(p => p.Split('.')[0])
                         .OrderBy(g => NombreModulo(g.Key)))
            {
                GruposDelSeleccionado.Add(new GrupoPermisosVista(
                    NombreModulo(grupo.Key),
                    grupo.OrderBy(p => p).ToList()));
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
            _navigationStore.ShowError("Elija un rol.");
            return;
        }

        var id = RolSeleccionado.Id;
        var nombre = RolSeleccionado.Nombre;
        _navigationStore.ConfirmarDesactivar(title: "Desactivar rol", message: $"¿Confirma desactivar el rol {nombre}? Los usuarios con este rol perderán sus permisos.", confirmCommand: new AsyncRelayCommand(async token => await EjecutarDesactivarAsync(id, nombre, token)), details: [("Rol:", nombre)]);
        await Task.CompletedTask;
    }

    private async Task CargarAsync(CancellationToken ct)
    {
        ErrorConsulta = null;
        await EjecutarOperacionAsync(async () =>
        {
            if (!await CargaAdministracion.CargarAsync(Roles, token => _mediador.Send(new ListarRoles(), token), _navigationStore, mensaje => ErrorConsulta = mensaje, ct))
            {
                return;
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
