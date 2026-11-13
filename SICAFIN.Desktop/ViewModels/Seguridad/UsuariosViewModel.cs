using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Application.Seguridad.Consultas;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.Presentation.Pagination;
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
    private readonly IDialogService _dialogos;

    [ObservableProperty]
    private UsuarioDto? _usuarioSeleccionado;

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

    [ObservableProperty]
    private string _searchText = string.Empty;

    public ObservableCollection<UsuarioDto> Usuarios { get; } = [];
    public ObservableCollection<RolAsignableDto> Roles { get; } = [];

    public PaginadorLista<UsuarioDto> PaginadorUsuarios { get; } = new(8);

    public IEnumerable<UsuarioDto> UsuariosVisibles => string.IsNullOrWhiteSpace(SearchText)
        ? Usuarios
        : Usuarios.Where(u =>
            u.Codigo.Contains(SearchText.Trim(), StringComparison.OrdinalIgnoreCase) ||
            u.Nombres.Contains(SearchText.Trim(), StringComparison.OrdinalIgnoreCase) ||
            u.Rol.Contains(SearchText.Trim(), StringComparison.OrdinalIgnoreCase));

    public bool PuedeGestionar => PuedeGestionarRoles && UsuarioSeleccionado != null;
    public bool EsUsuarioActual => UsuarioSeleccionado?.Id == _sesion.Id;
    public bool PuedeBloquearSeleccionado => PuedeGestionarRoles && UsuarioSeleccionado is { Activo: true, Bloqueado: false } && !EsUsuarioActual;
    public bool PuedeDesbloquearSeleccionado => PuedeGestionarRoles && UsuarioSeleccionado is { Activo: true, Bloqueado: true };
    public bool PuedeDesactivarSeleccionado => PuedeGestionarRoles && UsuarioSeleccionado is { Activo: true } && !EsUsuarioActual;
    public bool PuedeGestionarRoles => _sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.AdminUsuarios);
    public bool PuedeAsignarRol => PuedeGestionar && PuedeGestionarRoles;

    public UsuariosViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore, IDialogService? dialogos = null)
    {
        BusyMessage = "Cargando usuarios...";
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
        _dialogos = dialogos ?? new DialogService(mediador, navigationStore);
        Usuarios.CollectionChanged += (_, _) => PaginadorUsuarios.RefrescarFuente(UsuariosVisibles);
        IniciarCarga(CargarAsync, _navigationStore.MostrarErrorInesperado);
    }
    partial void OnUsuarioSeleccionadoChanged(UsuarioDto? value)
    {
        OnPropertyChanged(nameof(PuedeGestionar));
        OnPropertyChanged(nameof(PuedeAsignarRol));
        OnPropertyChanged(nameof(EsUsuarioActual));
        OnPropertyChanged(nameof(PuedeBloquearSeleccionado));
        OnPropertyChanged(nameof(PuedeDesbloquearSeleccionado));
        OnPropertyChanged(nameof(PuedeDesactivarSeleccionado));
        if (value != null)
        {
            RolId = value.RolId;
        }
    }

    partial void OnSearchTextChanged(string value)
    {
        OnPropertyChanged(nameof(UsuariosVisibles));
        PaginadorUsuarios.RefrescarFuente(UsuariosVisibles);
    }

    [RelayCommand]
    private void AplicarFiltro()
    {
        OnPropertyChanged(nameof(UsuariosVisibles));
        PaginadorUsuarios.RefrescarFuente(UsuariosVisibles);
    }

    [RelayCommand]
    private void LimpiarFiltros()
    {
        SearchText = string.Empty;
    }

    [RelayCommand]
    private void AlternarFormulario()
    {
        if (!PuedeGestionarRoles)
        {
            _navigationStore.MostrarAdvertencia("Necesita el permiso para gestionar usuarios.");
            return;
        }
        MostrarFormulario = _navigationStore.CurrentModalViewModel is not UsuarioRegistroViewModel;
        if (MostrarFormulario) _dialogos.MostrarRegistroUsuario(this);
        else _navigationStore.CloseModal();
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
        if (Codigo.Trim().Length > PoliticaCredencialesUi.LongitudMaximaCodigo)
        {
            AsignarError(nameof(Codigo), $"El código no puede superar {PoliticaCredencialesUi.LongitudMaximaCodigo} caracteres.");
            valido = false;
        }
        if (Nombres.Trim().Length > PoliticaCredencialesUi.LongitudMaximaNombres)
        {
            AsignarError(nameof(Nombres), $"Los nombres no pueden superar {PoliticaCredencialesUi.LongitudMaximaNombres} caracteres.");
            valido = false;
        }
        return valido;
    }

    private bool ValidarClave()
    {
        bool valido = !string.IsNullOrWhiteSpace(Clave)
            && Clave.Length >= PoliticaCredencialesUi.LongitudMinimaClave
            && Clave.Length <= PoliticaCredencialesUi.LongitudMaximaClave;
        string? error = Clave.Length > PoliticaCredencialesUi.LongitudMaximaClave
            ? $"La contraseña inicial no puede superar {PoliticaCredencialesUi.LongitudMaximaClave} caracteres."
            : valido ? null : $"La contraseña inicial debe tener mínimo {PoliticaCredencialesUi.LongitudMinimaClave} caracteres.";
        AsignarError(nameof(Clave), error);
        return valido;
    }

    private bool ValidarRol()
    {
        return ValidarSeleccion(RolId, nameof(RolId), "Elija el rol del usuario.");
    }

    [RelayCommand(CanExecute = nameof(PuedeRegistrar))]
    private async Task RegistrarAsync(CancellationToken ct)
    {
        if (!PuedeGestionarRoles || Ocupado || TokenVida.IsCancellationRequested) return;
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

            _navigationStore.MostrarExito($"Usuario {Codigo.Trim()} registrado correctamente.");
            MostrarFormulario = false;
            _navigationStore.CloseModal();
            Codigo = string.Empty;
            Nombres = string.Empty;
            Clave = string.Empty;
            await CargarAsync(ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Registrando usuario...");
    }

    [RelayCommand]
    private async Task BloquearAsync(CancellationToken ct)
    {
        if (!PuedeGestionarRoles || Ocupado || TokenVida.IsCancellationRequested) return;
        if (UsuarioSeleccionado is null)
        {
            _navigationStore.MostrarError("Elija un usuario.");
            return;
        }

        if (EsUsuarioActual)
        {
            _navigationStore.MostrarError("No puede bloquear su propia cuenta mientras mantiene una sesión abierta.");
            return;
        }

        var usuario = UsuarioSeleccionado;
        _navigationStore.ShowConfirmation(
            "Bloquear acceso",
            $"¿Bloquear temporalmente a {usuario.Codigo}? No podrá iniciar sesión hasta que otro administrador lo desbloquee.",
            "Bloquear",
            ConfirmacionUsuario(token => EjecutarBloqueoAsync(usuario.Id, usuario.Codigo, token)),
            true,
            ("Usuario:", usuario.Codigo),
            ("Rol:", usuario.Rol));
        await Task.CompletedTask;
    }

    [RelayCommand]
    private async Task DesbloquearAsync(CancellationToken ct)
    {
        if (!PuedeGestionarRoles || Ocupado || TokenVida.IsCancellationRequested) return;
        if (UsuarioSeleccionado is null)
        {
            _navigationStore.MostrarError("Elija un usuario.");
            return;
        }

        var usuario = UsuarioSeleccionado;
        _navigationStore.ShowConfirmation(
            "Restablecer acceso",
            $"¿Desbloquear a {usuario.Codigo}? Podrá volver a iniciar sesión inmediatamente.",
            "Desbloquear",
            ConfirmacionUsuario(token => EjecutarDesbloqueoAsync(usuario.Id, usuario.Codigo, token)),
            details: [("Usuario:", usuario.Codigo), ("Rol:", usuario.Rol)]);
        await Task.CompletedTask;
    }

    [RelayCommand]
    private async Task DesactivarAsync(CancellationToken ct)
    {
        if (!PuedeGestionarRoles || Ocupado || TokenVida.IsCancellationRequested) return;
        if (UsuarioSeleccionado is null)
        {
            _navigationStore.MostrarError("Elija un usuario.");
            return;
        }

        if (EsUsuarioActual)
        {
            _navigationStore.MostrarError("No puede desactivar su propia cuenta mientras mantiene una sesión abierta.");
            return;
        }

        var id = UsuarioSeleccionado.Id;
        var codigo = UsuarioSeleccionado.Codigo;
        _navigationStore.ConfirmarDesactivar(title: "Desactivar usuario", message: $"¿Desactivar al usuario {codigo}? Ya no podrá entrar al sistema.", confirmCommand: ConfirmacionUsuario(async token => await EjecutarDesactivarAsync(id, codigo, token)), details: [("Usuario:", codigo)]);
        await Task.CompletedTask;
    }

    [RelayCommand]
    private async Task AsignarRolAsync(CancellationToken ct)
    {
        if (!PuedeGestionarRoles || Ocupado || TokenVida.IsCancellationRequested) return;
        if (!PuedeGestionarRoles)
        {
            _navigationStore.MostrarError("No tiene permiso para asignar roles.", "Acceso restringido");
            return;
        }
        if (UsuarioSeleccionado is null)
        {
            _navigationStore.MostrarError("Elija un usuario.");
            return;
        }

        if (RolId == Guid.Empty)
        {
            _navigationStore.MostrarError("Elija el rol a asignar.");
            return;
        }

        var usuario = UsuarioSeleccionado;
        var rol = Roles.FirstOrDefault(r => r.Id == RolId);
        if (rol is null)
        {
            _navigationStore.MostrarError("El rol seleccionado ya no está disponible. Actualice la pantalla.");
            return;
        }
        if (usuario.RolId == rol.Id)
        {
            _navigationStore.MostrarAdvertencia($"{usuario.Codigo} ya tiene asignado el rol {rol.Nombre}.");
            return;
        }

        _navigationStore.ShowConfirmation(
            "Cambiar rol de acceso",
            EsUsuarioActual
                ? "Cambiar su propio rol cerrará su sesión. Deberá ingresar de nuevo con sus permisos actualizados."
                : $"¿Cambiar el rol de {usuario.Codigo}? Sus permisos se actualizarán en su próxima validación de sesión.",
            "Asignar rol",
            ConfirmacionUsuario(token => EjecutarAsignacionRolAsync(usuario.Id, usuario.Codigo, rol.Id, rol.Nombre, token)),
            details: [("Usuario:", usuario.Codigo), ("Rol actual:", usuario.Rol), ("Nuevo rol:", rol.Nombre)]);
        await Task.CompletedTask;
    }

    private AsyncRelayCommand ConfirmacionUsuario(Func<CancellationToken, Task> ejecutar)
    {
        var operador = _sesion.Id;
        var consumida = false;
        return new AsyncRelayCommand(async ct =>
        {
            if (consumida || !PuedeGestionarRoles || Ocupado || operador != _sesion.Id || TokenVida.IsCancellationRequested) return;
            consumida = true;
            await ejecutar(ct);
        });
    }

    private async Task CargarAsync(CancellationToken ct)
    {
        ErrorConsulta = null;
        await EjecutarOperacionAsync(async () =>
        {
            var seleccion = UsuarioSeleccionado?.Id;
            var pagina = PaginadorUsuarios.CurrentPage;
            if (!await CargaAdministracion.CargarAsync(Usuarios, token => _mediador.Send(new ListarUsuarios(), token), _navigationStore, mensaje => ErrorConsulta = mensaje, ct))
            {
                return;
            }

            UsuarioSeleccionado = Usuarios.FirstOrDefault(u => u.Id == seleccion);
            PaginadorUsuarios.GoToPageCommand.Execute(pagina);
            if (PuedeGestionarRoles)
            {
                await CargaAdministracion.CargarAsync(Roles,
                    token => _mediador.Send(new ListarRolesAsignables(), token), _navigationStore,
                    mensaje => ErrorConsulta = mensaje, ct);
            }
            else
            {
                Roles.Clear();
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

            _navigationStore.MostrarExito($"Usuario {codigo} desactivado.");
            await CargarAsync(ct);
        }, _navigationStore.MostrarErrorInesperado);
    }

    private async Task EjecutarBloqueoAsync(Guid id, string codigo, CancellationToken ct)
    {
        _navigationStore.CloseModal();
        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new BloquearUsuario(id, _sesion.UsuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }
            _navigationStore.MostrarExito($"Usuario {codigo} bloqueado.");
            await CargarAsync(ct);
        }, _navigationStore.MostrarErrorInesperado);
    }

    private async Task EjecutarDesbloqueoAsync(Guid id, string codigo, CancellationToken ct)
    {
        _navigationStore.CloseModal();
        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new DesbloquearUsuario(id, _sesion.UsuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }
            _navigationStore.MostrarExito($"Usuario {codigo} desbloqueado.");
            await CargarAsync(ct);
        }, _navigationStore.MostrarErrorInesperado);
    }

    private async Task EjecutarAsignacionRolAsync(Guid usuarioId, string codigo, Guid rolId, string rolNombre, CancellationToken ct)
    {
        _navigationStore.CloseModal();
        bool cambioPropio = usuarioId == _sesion.Id;
        bool asignado = false;
        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new AsignarRol(usuarioId, rolId, _sesion.UsuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }
            asignado = true;
            if (!cambioPropio)
            {
                _navigationStore.MostrarExito($"Rol {rolNombre} asignado a {codigo}.");
                await CargarAsync(ct);
            }
        }, _navigationStore.MostrarErrorInesperado);
        if (asignado && cambioPropio)
            _navigationStore.SolicitarCierreSesion();
    }
}
