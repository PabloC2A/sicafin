using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Application.Seguridad.Consultas;
using SICAFIN.Application.Seguridad.Dtos;
using Microsoft.Extensions.DependencyInjection;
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
/// Administración de accesos: usuarios, roles y clave propia.
/// El backend ya valida (clave ≥ 6, rol activo, código único); aquí solo ventanilla.
/// </summary>
public sealed partial class SeguridadViewModel : ViewModelBase
{
    private readonly IMediator _mediador = null!;
    private readonly SesionActual _sesion = null!;

    [ObservableProperty]
    private bool _ocupado;

    [ObservableProperty]
    private string? _error;

    [ObservableProperty]
    private string? _aviso;

    [ObservableProperty]
    private UsuarioDto? _usuarioSeleccionado;

    [ObservableProperty]
    private RolDto? _rolSeleccionado;

    [ObservableProperty]
    private string _codigo = string.Empty;

    [ObservableProperty]
    private string _nombres = string.Empty;

    [ObservableProperty]
    private string _clave = string.Empty;

    [ObservableProperty]
    private string _nombreRol = string.Empty;

    [ObservableProperty]
    private string? _descripcionRol;

    [ObservableProperty]
    private string _claveActual = string.Empty;

    [ObservableProperty]
    private string _claveNueva = string.Empty;

    [ObservableProperty]
    private int _selectedTabIndex;

    [ObservableProperty]
    private bool _mostrarFormularioUsuario;

    [ObservableProperty]
    private bool _mostrarFormularioRol;

    public ObservableCollection<UsuarioDto> Usuarios { get; } = [];
    public ObservableCollection<RolDto> Roles { get; } = [];
    public ObservableCollection<PermisoOpcion> Permisos { get; } =
        [.. SeguridadPermisos.Todos().Select(p => new PermisoOpcion(p))];

    public SeguridadViewModel(IMediator mediador, SesionActual sesion)
    {
        _mediador = mediador;
        _sesion = sesion;
        if (_mediador != null)
        {
            _ = CargarAsync(CancellationToken.None);
        }
    }

    public SeguridadViewModel() : this(
        App.Servicios != null ? App.Servicios.GetService<IMediator>()! : null!,
        App.Servicios != null ? App.Servicios.GetService<SesionActual>()! : null!) { }

    [RelayCommand]
    private void AlternarFormularioUsuario()
    {
        MostrarFormularioUsuario = !MostrarFormularioUsuario;
        if (!MostrarFormularioUsuario)
        {
            Codigo = string.Empty;
            Nombres = string.Empty;
            Clave = string.Empty;
        }
    }

    [RelayCommand]
    private void AlternarFormularioRol()
    {
        MostrarFormularioRol = !MostrarFormularioRol;
        if (!MostrarFormularioRol)
        {
            NombreRol = string.Empty;
            DescripcionRol = string.Empty;
            foreach (var p in Permisos) p.Seleccionado = false;
        }
    }

    [RelayCommand]
    private async Task CargarAsync(CancellationToken ct)
    {
        Error = null;
        try
        {
            Ocupado = true;
            var u = await _mediador.Send(new ListarUsuarios(), ct);
            if (!u.EsExitoso) { Error = string.Join(" ", u.Errores.Select(e => e.Mensaje)); return; }
            Usuarios.Clear();
            foreach (var x in u.Valor) Usuarios.Add(x);
            var r = await _mediador.Send(new ListarRoles(), ct);
            if (!r.EsExitoso) { Error = string.Join(" ", r.Errores.Select(e => e.Mensaje)); return; }
            Roles.Clear();
            foreach (var x in r.Valor) Roles.Add(x);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error = ex.Message; }
        finally { Ocupado = false; }
    }

    [RelayCommand]
    private async Task RegistrarUsuarioAsync(CancellationToken ct)
    {
        Error = null; Aviso = null;
        if (RolSeleccionado is null) { Error = "Seleccione el rol del usuario."; return; }
        if (string.IsNullOrWhiteSpace(Codigo) || string.IsNullOrWhiteSpace(Nombres))
        { Error = "Código y nombres son obligatorios."; return; }
        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new RegistrarUsuario(
                Codigo.Trim(), Nombres.Trim(), Clave, RolSeleccionado.Id, _sesion.UsuarioId), ct);
            if (!r.EsExitoso) { Error = string.Join(" ", r.Errores.Select(e => e.Mensaje)); return; }
            Aviso = $"Usuario {Codigo.Trim()} registrado correctamente.";
            MostrarFormularioUsuario = false;
            Codigo = string.Empty;
            Nombres = string.Empty;
            Clave = string.Empty;
            RolSeleccionado = null;
            await CargarAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error = ex.Message; }
        finally { Ocupado = false; }
    }

    [RelayCommand]
    private async Task BloquearAsync(CancellationToken ct)
    {
        Error = null; Aviso = null;
        if (UsuarioSeleccionado is null) { Error = "Seleccione un usuario."; return; }
        try
        {
            Ocupado = true;
            var r = await _mediador.Send(
                new BloquearUsuario(UsuarioSeleccionado.Id, _sesion.UsuarioId), ct);
            if (!r.EsExitoso) { Error = string.Join(" ", r.Errores.Select(e => e.Mensaje)); return; }
            Aviso = $"Usuario {UsuarioSeleccionado.Codigo} bloqueado.";
            await CargarAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error = ex.Message; }
        finally { Ocupado = false; }
    }

    [RelayCommand]
    private async Task DesbloquearAsync(CancellationToken ct)
    {
        Error = null; Aviso = null;
        if (UsuarioSeleccionado is null) { Error = "Seleccione un usuario."; return; }
        try
        {
            Ocupado = true;
            var r = await _mediador.Send(
                new DesbloquearUsuario(UsuarioSeleccionado.Id, _sesion.UsuarioId), ct);
            if (!r.EsExitoso) { Error = string.Join(" ", r.Errores.Select(e => e.Mensaje)); return; }
            Aviso = $"Usuario {UsuarioSeleccionado.Codigo} desbloqueado.";
            await CargarAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error = ex.Message; }
        finally { Ocupado = false; }
    }

    [RelayCommand]
    private async Task DesactivarUsuarioAsync(CancellationToken ct)
    {
        Error = null; Aviso = null;
        if (UsuarioSeleccionado is null) { Error = "Seleccione un usuario."; return; }
        try
        {
            Ocupado = true;
            var r = await _mediador.Send(
                new DesactivarUsuario(UsuarioSeleccionado.Id, _sesion.UsuarioId), ct);
            if (!r.EsExitoso) { Error = string.Join(" ", r.Errores.Select(e => e.Mensaje)); return; }
            Aviso = $"Usuario {UsuarioSeleccionado.Codigo} desactivado.";
            await CargarAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error = ex.Message; }
        finally { Ocupado = false; }
    }

    [RelayCommand]
    private async Task AsignarRolAsync(CancellationToken ct)
    {
        Error = null; Aviso = null;
        if (UsuarioSeleccionado is null || RolSeleccionado is null)
        { Error = "Seleccione usuario y rol."; return; }
        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new AsignarRol(
                UsuarioSeleccionado.Id, RolSeleccionado.Id, _sesion.UsuarioId), ct);
            if (!r.EsExitoso) { Error = string.Join(" ", r.Errores.Select(e => e.Mensaje)); return; }
            Aviso = $"Rol {RolSeleccionado.Nombre} asignado a {UsuarioSeleccionado.Codigo}.";
            await CargarAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error = ex.Message; }
        finally { Ocupado = false; }
    }

    [RelayCommand]
    private async Task CrearRolAsync(CancellationToken ct)
    {
        Error = null; Aviso = null;
        var elegidos = Permisos.Where(p => p.Seleccionado).Select(p => p.Nombre).ToList();
        if (string.IsNullOrWhiteSpace(NombreRol)) { Error = "El nombre del rol es obligatorio."; return; }
        if (elegidos.Count == 0) { Error = "Marque al menos un permiso."; return; }
        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new CrearRol(
                NombreRol.Trim(),
                string.IsNullOrWhiteSpace(DescripcionRol) ? null : DescripcionRol.Trim(),
                elegidos, _sesion.UsuarioId), ct);
            if (!r.EsExitoso) { Error = string.Join(" ", r.Errores.Select(e => e.Mensaje)); return; }
            Aviso = $"Rol {NombreRol.Trim()} creado correctamente.";
            MostrarFormularioRol = false;
            NombreRol = string.Empty;
            DescripcionRol = string.Empty;
            foreach (var p in Permisos) p.Seleccionado = false;
            await CargarAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error = ex.Message; }
        finally { Ocupado = false; }
    }

    [RelayCommand]
    private async Task DesactivarRolAsync(CancellationToken ct)
    {
        Error = null; Aviso = null;
        if (RolSeleccionado is null) { Error = "Seleccione un rol."; return; }
        try
        {
            Ocupado = true;
            var r = await _mediador.Send(
                new DesactivarRol(RolSeleccionado.Id, _sesion.UsuarioId), ct);
            if (!r.EsExitoso) { Error = string.Join(" ", r.Errores.Select(e => e.Mensaje)); return; }
            Aviso = $"Rol {RolSeleccionado.Nombre} desactivado.";
            await CargarAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error = ex.Message; }
        finally { Ocupado = false; }
    }

    [RelayCommand]
    private async Task CambiarClaveAsync(CancellationToken ct)
    {
        Error = null; Aviso = null;
        if (string.IsNullOrWhiteSpace(ClaveActual) || string.IsNullOrWhiteSpace(ClaveNueva))
        { Error = "Actual y nueva son obligatorias."; return; }
        try
        {
            Ocupado = true;
            var r = await _mediador.Send(
                new CambiarClave(_sesion.Id, ClaveActual, ClaveNueva), ct);
            if (!r.EsExitoso) { Error = string.Join(" ", r.Errores.Select(e => e.Mensaje)); return; }
            Aviso = "Clave actualizada.";
            ClaveActual = ClaveNueva = string.Empty;
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error = ex.Message; }
        finally { Ocupado = false; }
    }
}
