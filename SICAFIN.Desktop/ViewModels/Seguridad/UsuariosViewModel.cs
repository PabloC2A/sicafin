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

namespace SICAFIN.Desktop.ViewModels.Seguridad;

/// <summary>
/// Administración de usuarios: registro, bloqueo, baja y asignación de rol.
/// </summary>
public sealed partial class UsuariosViewModel : ViewModelBase
{
    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly NavigationStore _navigationStore;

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

    public UsuariosViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore)
    {
        BusyMessage = "Cargando usuarios...";
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
        IniciarCarga(CargarAsync, _navigationStore.MostrarErrorInesperado);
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

    partial void OnCodigoChanged(string value)
    {
        RevalidarSiTieneError(nameof(Codigo), ValidarCodigoNombres);
        RegistrarCommand.NotifyCanExecuteChanged();
    }

    partial void OnNombresChanged(string value)
    {
        RevalidarSiTieneError(nameof(Nombres), ValidarCodigoNombres);
        RegistrarCommand.NotifyCanExecuteChanged();
    }

    partial void OnClaveChanged(string value)
    {
        RevalidarSiTieneError(nameof(Clave), ValidarClave);
        RegistrarCommand.NotifyCanExecuteChanged();
    }

    partial void OnRolIdChanged(Guid value)
    {
        RevalidarSiTieneError(nameof(RolId), ValidarRol);
        RegistrarCommand.NotifyCanExecuteChanged();
    }

    private bool PuedeRegistrar() =>
        ObtenerError(nameof(Codigo)) is null
        && ObtenerError(nameof(Nombres)) is null
        && ObtenerError(nameof(Clave)) is null
        && ObtenerError(nameof(RolId)) is null;

    private bool ValidarCodigoNombres()
    {
        bool valido = ValidarRequerido(Codigo, nameof(Codigo), "código");
        valido &= ValidarRequerido(Nombres, nameof(Nombres), "nombres");
        return valido;
    }

    private bool ValidarClave()
    {
        bool valido = !string.IsNullOrWhiteSpace(Clave) && Clave.Length >= 6;
        AsignarError(nameof(Clave), valido ? null : "La contraseña inicial debe tener mínimo 6 caracteres.");
        return valido;
    }

    private bool ValidarRol()
    {
        bool valido = RolId != Guid.Empty;
        AsignarError(nameof(RolId), valido ? null : "Seleccione el rol del usuario.");
        return valido;
    }

    [RelayCommand(CanExecute = nameof(PuedeRegistrar))]
    private async Task RegistrarAsync(CancellationToken ct)
    {
        bool valido = ValidarCodigoNombres();
        valido &= ValidarClave();
        valido &= ValidarRol();
        if (!valido)
        {
            RegistrarCommand.NotifyCanExecuteChanged();
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = _sesion.UsuarioId;
            var r = await _mediador.Send(new RegistrarUsuario(
                Codigo.Trim(), Nombres.Trim(), Clave, RolId, usuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.ShowSuccess($"Usuario {Codigo.Trim()} registrado correctamente.");
            MostrarFormulario = false;
            Codigo = string.Empty;
            Nombres = string.Empty;
            Clave = string.Empty;
            await CargarAsync(ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Registrando usuario...");
    }

    [RelayCommand]
    private async Task BloquearAsync(CancellationToken ct)
    {
        if (UsuarioSeleccionado is null)
        {
            _navigationStore.ShowError("Seleccione un usuario.");
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = _sesion.UsuarioId;
            var r = await _mediador.Send(new BloquearUsuario(UsuarioSeleccionado.Id, usuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.ShowSuccess($"Usuario {UsuarioSeleccionado.Codigo} bloqueado.");
            await CargarAsync(ct);
        }, _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand]
    private async Task DesbloquearAsync(CancellationToken ct)
    {
        if (UsuarioSeleccionado is null)
        {
            _navigationStore.ShowError("Seleccione un usuario.");
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = _sesion.UsuarioId;
            var r = await _mediador.Send(new DesbloquearUsuario(UsuarioSeleccionado.Id, usuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.ShowSuccess($"Usuario {UsuarioSeleccionado.Codigo} desbloqueado.");
            await CargarAsync(ct);
        }, _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand]
    private async Task DesactivarAsync(CancellationToken ct)
    {
        if (UsuarioSeleccionado is null)
        {
            _navigationStore.ShowError("Seleccione un usuario.");
            return;
        }

        var id = UsuarioSeleccionado.Id;
        var codigo = UsuarioSeleccionado.Codigo;
        _navigationStore.ShowConfirmation(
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
            _navigationStore.ShowError("Seleccione un usuario.");
            return;
        }

        if (RolId == Guid.Empty)
        {
            _navigationStore.ShowError("Seleccione el rol a asignar.");
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = _sesion.UsuarioId;
            var rol = Roles.FirstOrDefault(r => r.Id == RolId);
            var r = await _mediador.Send(new AsignarRol(UsuarioSeleccionado.Id, RolId, usuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.ShowSuccess($"Rol {rol?.Nombre ?? "?"} asignado a {UsuarioSeleccionado.Codigo}.");
            await CargarAsync(ct);
        }, _navigationStore.MostrarErrorInesperado);
    }

    private async Task CargarAsync(CancellationToken ct)
    {
        await EjecutarOperacionAsync(async () =>
        {
            var u = await _mediador.Send(new ListarUsuarios(), ct);
            if (!u.EsExitoso)
            {
                _navigationStore.MostrarErrores(u.Errores);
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
        }, _navigationStore.MostrarErrorInesperado);
    }

    private async Task EjecutarDesactivarAsync(Guid id, string codigo, CancellationToken ct)
    {
        _navigationStore.CloseModal();

        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = _sesion.UsuarioId;
            var r = await _mediador.Send(new DesactivarUsuario(id, usuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.ShowSuccess($"Usuario {codigo} desactivado.");
            await CargarAsync(ct);
        }, _navigationStore.MostrarErrorInesperado);
    }
}
