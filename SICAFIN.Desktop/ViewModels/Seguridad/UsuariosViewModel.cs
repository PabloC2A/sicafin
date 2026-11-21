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
using SICAFIN.Application.Common;
using SeguridadPermisos = SICAFIN.Domain.Seguridad.Permisos;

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
    private readonly ObservadorSesion _observadorSesion;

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
    public bool CuentaFueraDeAlcance => UsuarioSeleccionado is { PuedeAdministrar: false };
    public bool EsUsuarioActual => UsuarioSeleccionado?.Id == _sesion.Id;
    public bool PuedeBloquearSeleccionado => PuedeGestionarRoles && UsuarioSeleccionado is { PuedeAdministrar: true, Activo: true, Bloqueado: false } && !EsUsuarioActual;
    public bool PuedeDesbloquearSeleccionado => PuedeGestionarRoles && UsuarioSeleccionado is { PuedeAdministrar: true, Activo: true, Bloqueado: true };
    public bool PuedeDesactivarSeleccionado => PuedeGestionarRoles && UsuarioSeleccionado is { PuedeAdministrar: true, Activo: true } && !EsUsuarioActual;
    public bool PuedeGestionarRoles => _sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.AdminUsuarios);
    public bool PuedeAsignarRol => PuedeGestionar && UsuarioSeleccionado is { PuedeAdministrar: true } usuario
        && !string.Equals(usuario.Codigo, "admin", StringComparison.OrdinalIgnoreCase)
        && Roles.Count > 0 && !HayErrorConsulta;

    public UsuariosViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore, IDialogService? dialogos = null)
    {
        BusyMessage = "Cargando usuarios...";
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
        _dialogos = dialogos ?? new DialogService(mediador, navigationStore);
        _observadorSesion = new ObservadorSesion(sesion, AlCambiarSesion);
        Usuarios.CollectionChanged += (_, _) => PaginadorUsuarios.RefrescarFuente(UsuariosVisibles);
        Roles.CollectionChanged += (_, _) => OnPropertyChanged(nameof(PuedeAsignarRol));
        IniciarCarga(CargarAsync, _navigationStore.MostrarErrorInesperado);
    }
    partial void OnUsuarioSeleccionadoChanged(UsuarioDto? value)
    {
        OnPropertyChanged(nameof(PuedeGestionar));
        OnPropertyChanged(nameof(CuentaFueraDeAlcance));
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
        if (Ocupado || TokenVida.IsCancellationRequested) return;
        if (!PuedeGestionarRoles)
        {
            _navigationStore.MostrarAdvertencia("Necesita el permiso para gestionar usuarios.");
            return;
        }
        MostrarFormulario = _navigationStore.CurrentModalViewModel is not UsuarioRegistroViewModel;
        if (MostrarFormulario)
        {
            Clave = string.Empty;
            RolId = Guid.Empty;
            _dialogos.MostrarRegistroUsuario(this);
        }
        else _navigationStore.CloseModal();
        if (!MostrarFormulario)
        {
            LimpiarRegistro();
        }
    }

    internal void LimpiarRegistro()
    {
        MostrarFormulario = false;
        Codigo = Nombres = Clave = string.Empty;
        RolId = UsuarioSeleccionado?.RolId ?? Guid.Empty;
        LimpiarErrores();
    }

    protected override void AlActivar() => _observadorSesion.Iniciar();

    protected override void AlDesactivar()
    {
        _observadorSesion.Detener();
        LimpiarRegistro();
    }

    private void AlCambiarSesion()
    {
        UsuarioSeleccionado = null;
        Usuarios.Clear(); Roles.Clear();
        LimpiarRegistro();
        if (_navigationStore.CurrentModalViewModel is UsuarioRegistroViewModel dialogo
            && ReferenceEquals(dialogo.Padre, this)) _navigationStore.CloseModal();
        ErrorConsulta = "La sesión cambió. Actualice la consulta para continuar.";
        OnPropertyChanged(nameof(PuedeGestionarRoles));
        OnPropertyChanged(nameof(PuedeGestionar));
        OnPropertyChanged(nameof(PuedeAsignarRol));
        OnPropertyChanged(nameof(PuedeBloquearSeleccionado));
        OnPropertyChanged(nameof(PuedeDesbloquearSeleccionado));
        OnPropertyChanged(nameof(PuedeDesactivarSeleccionado));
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
        return ValidarSeleccion(Roles.Select(rol => rol.Id), RolId, nameof(RolId), "Elija el rol del usuario.");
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

        using var ligada = CancellationTokenSource.CreateLinkedTokenSource(ct, TokenVida);
        var sesion = new SesionDeOperacion(_sesion, ligada.Token);
        var modal = _navigationStore.CurrentModalViewModel;
        bool Vigente() => sesion.SigueVigente(SeguridadPermisos.AdminUsuarios)
            && ReferenceEquals(modal, _navigationStore.CurrentModalViewModel);
        var codigo = Codigo.Trim();
        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new RegistrarUsuario(
                codigo, Nombres.Trim(), Clave, RolId, sesion.UsuarioId), ligada.Token);
            if (!Vigente()) return;
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.MostrarExito($"Usuario {codigo} registrado correctamente.");
            MostrarFormulario = false;
            _navigationStore.CloseModal();
            LimpiarRegistro();
            await CargarAsync(ligada.Token);
        }, ex => { if (Vigente()) _navigationStore.MostrarErrorInesperado(ex); }, mensaje: "Registrando usuario...");
    }

    [RelayCommand]
    private async Task BloquearAsync(CancellationToken ct)
    {
        if (!PuedeGestionarRoles || CuentaFueraDeAlcance || Ocupado || TokenVida.IsCancellationRequested) return;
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
        if (!PuedeGestionarRoles || CuentaFueraDeAlcance || Ocupado || TokenVida.IsCancellationRequested) return;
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
        if (!PuedeGestionarRoles || CuentaFueraDeAlcance || Ocupado || TokenVida.IsCancellationRequested) return;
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
        if (!PuedeGestionarRoles || CuentaFueraDeAlcance || Ocupado || TokenVida.IsCancellationRequested) return;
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
        var vida = TokenVida;
        var sesion = new SesionDeOperacion(_sesion, vida);
        var consumida = false;
        return new AsyncRelayCommand(async ct =>
        {
            if (consumida || !sesion.SigueVigente(SeguridadPermisos.AdminUsuarios) || Ocupado) return;
            consumida = true;
            using var ligada = CancellationTokenSource.CreateLinkedTokenSource(ct, vida);
            await ejecutar(ligada.Token);
        });
    }

    private async Task CargarAsync(CancellationToken ct)
    {
        if (!PuedeGestionarRoles)
        {
            Usuarios.Clear(); Roles.Clear(); UsuarioSeleccionado = null;
            ErrorConsulta = "No tiene permiso para consultar usuarios.";
            return;
        }
        using var ligada = CancellationTokenSource.CreateLinkedTokenSource(ct, TokenVida);
        var sesion = new SesionDeOperacion(_sesion, ligada.Token);
        bool Vigente() => sesion.SigueVigente(SeguridadPermisos.AdminUsuarios);
        ErrorConsulta = null;
        await EjecutarOperacionAsync(async () =>
        {
            var seleccion = UsuarioSeleccionado?.Id;
            var pagina = PaginadorUsuarios.CurrentPage;
            if (!await CargaAdministracion.CargarAsync(Usuarios,
                token => _mediador.Send(new ListarUsuarios(), token), _navigationStore,
                mensaje => ErrorConsulta = mensaje, ligada.Token, Vigente))
            {
                if (Vigente()) { UsuarioSeleccionado = null; Roles.Clear(); }
                return;
            }

            UsuarioSeleccionado = Usuarios.FirstOrDefault(u => u.Id == seleccion);
            PaginadorUsuarios.GoToPageCommand.Execute(pagina);
            if (!await CargaAdministracion.CargarAsync(Roles,
                token => _mediador.Send(new ListarRolesAsignables(), token), _navigationStore,
                mensaje => ErrorConsulta = mensaje, ligada.Token, Vigente) && Vigente()) Roles.Clear();
        }, ex => { if (Vigente()) _navigationStore.MostrarErrorInesperado(ex); });
    }

    private Task EjecutarDesactivarAsync(Guid id, string codigo, CancellationToken ct)
        => EjecutarAccionUsuarioAsync(actor => new DesactivarUsuario(id, actor), $"Usuario {codigo} desactivado.", ct);

    private Task EjecutarBloqueoAsync(Guid id, string codigo, CancellationToken ct)
        => EjecutarAccionUsuarioAsync(actor => new BloquearUsuario(id, actor), $"Usuario {codigo} bloqueado.", ct);

    private Task EjecutarDesbloqueoAsync(Guid id, string codigo, CancellationToken ct)
        => EjecutarAccionUsuarioAsync(actor => new DesbloquearUsuario(id, actor), $"Usuario {codigo} desbloqueado.", ct);

    private Task EjecutarAsignacionRolAsync(Guid usuarioId, string codigo, Guid rolId, string rolNombre, CancellationToken ct)
        => EjecutarAccionUsuarioAsync(actor => new AsignarRol(usuarioId, rolId, actor),
            $"Rol {rolNombre} asignado a {codigo}.", ct, cerrarSesionPropia: usuarioId == _sesion.Id);

    private async Task EjecutarAccionUsuarioAsync(Func<string, IComando<Guid>> crearComando,
        string mensaje, CancellationToken ct, bool cerrarSesionPropia = false)
    {
        _navigationStore.CloseModal();
        using var ligada = CancellationTokenSource.CreateLinkedTokenSource(ct, TokenVida);
        var sesion = new SesionDeOperacion(_sesion, ligada.Token);
        var aplicada = false;
        await EjecutarOperacionAsync(async () =>
        {
            var resultado = await _mediador.Send(crearComando(sesion.UsuarioId), ligada.Token);
            if (!sesion.SigueVigente(SeguridadPermisos.AdminUsuarios)) return;
            if (!resultado.EsExitoso)
            {
                _navigationStore.MostrarErrores(resultado.Errores);
                return;
            }
            aplicada = true;
            if (!cerrarSesionPropia)
            {
                _navigationStore.MostrarExito(mensaje);
                await CargarAsync(ligada.Token);
            }
        }, ex =>
        {
            if (sesion.SigueVigente(SeguridadPermisos.AdminUsuarios)) _navigationStore.MostrarErrorInesperado(ex);
        });
        if (aplicada && cerrarSesionPropia && sesion.SigueVigente(SeguridadPermisos.AdminUsuarios))
            _navigationStore.SolicitarCierreSesion();
    }
}
