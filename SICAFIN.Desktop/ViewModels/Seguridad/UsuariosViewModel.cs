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

namespace SICAFIN.Desktop.ViewModels.Seguridad;

/// <summary>
/// Administración de usuarios: registro, bloqueo, baja y asignación de rol.
/// </summary>
public sealed partial class UsuariosViewModel : ViewModelBase, IBusyState
{
    private readonly IMediator _mediador = null!;
    private readonly SesionActual _sesion = null!;
    private NavigationStore? _navigationStore;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBusy))]
    private bool _ocupado;

    public bool IsBusy => Ocupado;

    [ObservableProperty]
    private string _busyMessage = "Cargando usuarios...";

    [ObservableProperty]
    private UsuarioDto? _usuarioSeleccionado;

    [ObservableProperty]
    private RolDto? _rolSeleccionado;

    [ObservableProperty]
    private bool _mostrarFormulario;

    [ObservableProperty]
    private string _codigo = string.Empty;

    [ObservableProperty]
    private string _nombres = string.Empty;

    [ObservableProperty]
    private string _clave = string.Empty;

    [ObservableProperty]
    private Guid _rolId;

    public ObservableCollection<UsuarioDto> Usuarios { get; } = [];
    public ObservableCollection<RolDto> Roles { get; } = [];

    public bool PuedeGestionar => UsuarioSeleccionado != null;

    public UsuariosViewModel(IMediator mediador, SesionActual sesion)
    {
        _mediador = mediador;
        _sesion = sesion;
        _ = CargarAsync(CancellationToken.None);
    }

    public UsuariosViewModel() : this(
        App.Servicios != null ? App.Servicios.GetService<IMediator>()! : null!,
        App.Servicios != null ? App.Servicios.GetService<SesionActual>()! : null!) { }

    public void SetNavigationStore(NavigationStore navigationStore)
    {
        _navigationStore = navigationStore;
    }

    partial void OnUsuarioSeleccionadoChanged(UsuarioDto? value)
    {
        OnPropertyChanged(nameof(PuedeGestionar));
        if (value != null)
        {
            RolId = value.RolId;
        }
    }

    [RelayCommand]
    private void AlternarFormulario()
    {
        MostrarFormulario = !MostrarFormulario;
        if (!MostrarFormulario)
        {
            Codigo = string.Empty;
            Nombres = string.Empty;
            Clave = string.Empty;
        }
    }

    [RelayCommand]
    private async Task RegistrarAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(Codigo) || string.IsNullOrWhiteSpace(Nombres))
        {
            _navigationStore?.ShowError("Código y nombres son obligatorios.");
            return;
        }

        if (string.IsNullOrWhiteSpace(Clave) || Clave.Length < 6)
        {
            _navigationStore?.ShowError("La contraseña inicial debe tener mínimo 6 caracteres.");
            return;
        }

        if (RolId == Guid.Empty)
        {
            _navigationStore?.ShowError("Seleccione el rol del usuario.");
            return;
        }

        try
        {
            Ocupado = true;
            BusyMessage = "Registrando usuario...";
            var usuarioId = _sesion?.UsuarioId ?? "admin";
            var r = await _mediador.Send(new RegistrarUsuario(
                Codigo.Trim(), Nombres.Trim(), Clave, RolId, usuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess($"Usuario {Codigo.Trim()} registrado correctamente.");
            MostrarFormulario = false;
            Codigo = string.Empty;
            Nombres = string.Empty;
            Clave = string.Empty;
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
    private async Task BloquearAsync(CancellationToken ct)
    {
        if (UsuarioSeleccionado is null)
        {
            _navigationStore?.ShowError("Seleccione un usuario.");
            return;
        }

        try
        {
            Ocupado = true;
            var usuarioId = _sesion?.UsuarioId ?? "admin";
            var r = await _mediador.Send(new BloquearUsuario(UsuarioSeleccionado.Id, usuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess($"Usuario {UsuarioSeleccionado.Codigo} bloqueado.");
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
    private async Task DesbloquearAsync(CancellationToken ct)
    {
        if (UsuarioSeleccionado is null)
        {
            _navigationStore?.ShowError("Seleccione un usuario.");
            return;
        }

        try
        {
            Ocupado = true;
            var usuarioId = _sesion?.UsuarioId ?? "admin";
            var r = await _mediador.Send(new DesbloquearUsuario(UsuarioSeleccionado.Id, usuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess($"Usuario {UsuarioSeleccionado.Codigo} desbloqueado.");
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
    private async Task DesactivarAsync(CancellationToken ct)
    {
        if (UsuarioSeleccionado is null)
        {
            _navigationStore?.ShowError("Seleccione un usuario.");
            return;
        }

        var id = UsuarioSeleccionado.Id;
        var codigo = UsuarioSeleccionado.Codigo;
        _navigationStore?.ShowConfirmation(
            title: "Desactivar usuario",
            message: $"¿Confirma dar de baja al usuario {codigo}? Perderá el acceso al sistema.",
            confirmText: "Desactivar",
            confirmCommand: new AsyncRelayCommand(async token => await EjecutarDesactivarAsync(id, codigo, token)),
            isDanger: true,
            details: [("Usuario:", codigo)]);
        await Task.CompletedTask;
    }

    [RelayCommand]
    private async Task AsignarRolAsync(CancellationToken ct)
    {
        if (UsuarioSeleccionado is null)
        {
            _navigationStore?.ShowError("Seleccione un usuario.");
            return;
        }

        if (RolId == Guid.Empty)
        {
            _navigationStore?.ShowError("Seleccione el rol a asignar.");
            return;
        }

        try
        {
            Ocupado = true;
            var usuarioId = _sesion?.UsuarioId ?? "admin";
            var rol = Roles.FirstOrDefault(r => r.Id == RolId);
            var r = await _mediador.Send(new AsignarRol(UsuarioSeleccionado.Id, RolId, usuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess($"Rol {rol?.Nombre ?? "?"} asignado a {UsuarioSeleccionado.Codigo}.");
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
            var u = await _mediador.Send(new ListarUsuarios(), ct);
            if (!u.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", u.Errores.Select(e => e.Mensaje)));
                return;
            }

            Usuarios.Clear();
            foreach (var x in u.Valor)
            {
                Usuarios.Add(x);
            }

            var r = await _mediador.Send(new ListarRoles(), ct);
            if (r.EsExitoso)
            {
                Roles.Clear();
                foreach (var x in r.Valor)
                {
                    Roles.Add(x);
                }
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

    private async Task EjecutarDesactivarAsync(Guid id, string codigo, CancellationToken ct)
    {
        _navigationStore?.CloseModal();

        try
        {
            Ocupado = true;
            var usuarioId = _sesion?.UsuarioId ?? "admin";
            var r = await _mediador.Send(new DesactivarUsuario(id, usuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess($"Usuario {codigo} desactivado.");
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
