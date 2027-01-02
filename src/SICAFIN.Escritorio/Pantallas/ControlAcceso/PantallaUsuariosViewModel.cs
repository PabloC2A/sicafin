using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.ControlAcceso;
using SICAFIN.Contratos.Socios;
using SICAFIN.Escritorio.Controles;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion.Paginacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Opción legible de rol para selectores sin exponer identificadores UUID al operador.</summary>
public sealed record OpcionRolUsuario(string RolId, string Nombre)
{
    /// <inheritdoc />
    public override string ToString() => Nombre;
}

/// <summary>Fila de usuario mostrada en la tabla de cuentas registradas.</summary>
/// <param name="UsuarioId">Identificador UUID del usuario.</param>
/// <param name="Codigo">Nombre de usuario o código de acceso.</param>
/// <param name="Nombres">Nombre descriptivo mostrado en la tabla.</param>
/// <param name="Rol">Rol principal o resumen de roles asignados.</param>
/// <param name="UltimoAcceso">Fecha y hora del último acceso registrado.</param>
/// <param name="Estado">Estado textual de la cuenta.</param>
/// <param name="Activo">Indica si la cuenta está activa.</param>
/// <param name="Bloqueado">Indica si la cuenta se encuentra bloqueada.</param>
public sealed record FilaUsuarioTabla(
    string UsuarioId,
    string Codigo,
    string? Nombres,
    string Rol,
    DateTimeOffset? UltimoAcceso,
    string Estado,
    bool Activo,
    bool Bloqueado)
{
    /// <summary>Indica que la cuenta se muestra como activa, sin bloqueo.</summary>
    public bool ActivoSinBloqueo => Activo && !Bloqueado;

    /// <summary>Indica que la cuenta se muestra como inactiva, sin bloqueo.</summary>
    public bool InactivoSinBloqueo => !Activo && !Bloqueado;
}

/// <summary>Captura y administración visual de usuarios y asignaciones de roles.</summary>
public sealed partial class PantallaUsuariosViewModel : PantallaEscrituraViewModel, IPantalla
{
    internal const string PermisoGestionarAcceso = CatalogoPermisos.DesbloquearODarDeBajaAUsuario;

    private readonly List<FilaUsuarioTabla> _usuariosEnTabla = [];
    private string? _textoPersonaConfirmada;
    private GestionarAccesoUsuarioSolicitud? _accesoPendiente;

    /// <summary>Inicializa la gestión de usuarios con su buscador de personas.</summary>
    public PantallaUsuariosViewModel(CanalServicio canal) : base(canal)
    {
        BuscadorPersonaNuevoUsuario = new BuscadorSocioPredictivoViewModel(
            canal,
            SeleccionarPersonaParaUsuarioAsync,
            BuscarTextoPersonaParaUsuarioAsync);
        BuscadorPersonaNuevoUsuario.PropertyChanged += AlCambiarBuscadorPersona;
    }

    /// <summary>Buscador de personas para el alta de usuarios.</summary>
    public BuscadorSocioPredictivoViewModel BuscadorPersonaNuevoUsuario { get; }

    /// <summary>Indica si la sesión tiene el rol y el permiso de gestión de acceso.</summary>
    [ObservableProperty]
    public partial bool PuedeGestionarAcceso { get; private set; }

    /// <summary>Identificador de la cuenta que se desea gestionar.</summary>
    [NotifyPropertyChangedFor(nameof(ResumenUsuarioAcceso))]
    [ObservableProperty]
    public partial string UsuarioAccesoId { get; set; } = string.Empty;

    /// <summary>Fecha efectiva de baja en formato ISO.</summary>
    [ObservableProperty]
    public partial string FechaBajaAcceso { get; set; } = string.Empty;

    /// <summary>Acción y cuenta exactas que se enviarán si el operador confirma.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HayConfirmacionAcceso))]
    public partial string ConfirmacionAcceso { get; private set; } = string.Empty;

    /// <summary>Indica si el operador debe confirmar la acción preparada.</summary>
    public bool HayConfirmacionAcceso => ConfirmacionAcceso.Length > 0;

    /// <inheritdoc />
    public override void AplicarSesion(ContextoSesionCliente sesion)
    {
        ArgumentNullException.ThrowIfNull(sesion);
        EstablecerAutorizacionAcceso(sesion.TieneCapacidad(PermisoGestionarAcceso));
    }

    internal void EstablecerAutorizacionAcceso(bool autorizada)
    {
        PuedeGestionarAcceso = autorizada;
        if (!autorizada)
        {
            MostrarModalAcceso = false;
            CancelarGestionAcceso();
        }
    }

    /// <inheritdoc />
    public string Titulo => "Usuarios del sistema";

    /// <inheritdoc />
    public string Modulo => "Seguridad y administración";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.AdministrarUsuariosYRoles];

    /// <summary>Paginador de cuentas consultadas o confirmadas por el servidor.</summary>
    public PaginadorLista<FilaUsuarioTabla> PaginadorUsuarios { get; } = new(8);

    /// <summary>Texto consultado por usuario, nombre o identificación de la persona.</summary>
    [ObservableProperty]
    public partial string TextoBusqueda { get; set; } = string.Empty;

    /// <summary>Cuenta seleccionada actualmente en la tabla.</summary>
    [ObservableProperty]
    public partial FilaUsuarioTabla? UsuarioSeleccionado { get; set; }

    /// <summary>Indica si el diálogo modal de creación de usuario está visible.</summary>
    [ObservableProperty]
    public partial bool MostrarModalNuevoUsuario { get; set; }

    /// <summary>Indica si está abierto el panel lateral de roles.</summary>
    [ObservableProperty]
    public partial bool MostrarPanelRoles { get; private set; }

    /// <summary>Indica si está abierto el diálogo modal de acceso de la cuenta.</summary>
    [ObservableProperty]
    public partial bool MostrarModalAcceso { get; private set; }

    /// <summary>Identificador de la persona existente.</summary>
    [ObservableProperty]
    public partial string PersonaId { get; set; } = string.Empty;

    /// <summary>Cédula o pasaporte para buscar la persona al crear un usuario sin escribir UUID.</summary>
    [ObservableProperty]
    public partial string IdentificacionPersonaBusqueda { get; set; } = string.Empty;

    /// <summary>Resumen legible de la persona localizada para el nuevo usuario.</summary>
    [ObservableProperty]
    public partial string ResumenPersonaSeleccionada { get; set; } = string.Empty;

    /// <summary>Catálogo de roles cargados desde el servidor para selección sin UUID.</summary>
    public ObservableCollection<OpcionRolUsuario> RolesDisponibles { get; } = [];

    /// <summary>Rol seleccionado en el panel lateral de asignación/retiro.</summary>
    [ObservableProperty]
    public partial OpcionRolUsuario? RolSeleccionado { get; set; }

    /// <summary>Rol seleccionado para añadir a la lista de roles iniciales del nuevo usuario.</summary>
    [ObservableProperty]
    public partial OpcionRolUsuario? RolInicialSeleccionado { get; set; }

    /// <summary>Resumen legible de la cuenta en el panel de gestión de roles.</summary>
    public string ResumenUsuarioRoles =>
        string.IsNullOrWhiteSpace(UsuarioId)
            ? "Seleccione una cuenta de la tabla."
            : UsuarioSeleccionado is { } fila && string.Equals(fila.UsuarioId, UsuarioId, StringComparison.OrdinalIgnoreCase)
                ? string.IsNullOrWhiteSpace(fila.Nombres) ? fila.Codigo : $"{fila.Codigo} · {fila.Nombres}"
                : $"Cuenta seleccionada ({UsuarioId})";

    partial void OnRolSeleccionadoChanged(OpcionRolUsuario? value)
    {
        if (value is not null)
        {
            RolId = value.RolId;
        }
    }

    /// <summary>Nombre de usuario.</summary>
    [ObservableProperty]
    public partial string NombreUsuario { get; set; } = string.Empty;

    /// <summary>Clave inicial.</summary>
    [ObservableProperty]
    public partial string ContraseniaInicial { get; set; } = string.Empty;

    /// <summary>Segundo factor activo.</summary>
    [ObservableProperty]
    public partial bool SegundoFactorActivo { get; set; }

    /// <summary>Fecha de alta ISO.</summary>
    [ObservableProperty]
    public partial string FechaAlta { get; set; } = string.Empty;

    /// <summary>Roles iniciales con vigencias.</summary>
    [ObservableProperty]
    public partial string RolesInicialesTexto { get; set; } = string.Empty;

    /// <summary>Identificador de usuario existente.</summary>
    [ObservableProperty]
    public partial string UsuarioId { get; set; } = string.Empty;

    /// <summary>Identificador del rol.</summary>
    [ObservableProperty]
    public partial string RolId { get; set; } = string.Empty;

    /// <summary>Inicio de vigencia ISO.</summary>
    [ObservableProperty]
    public partial string Desde { get; set; } = string.Empty;

    /// <summary>Fin de vigencia ISO opcional.</summary>
    [ObservableProperty]
    public partial string Hasta { get; set; } = string.Empty;

    /// <summary>Fecha de retiro ISO.</summary>
    [ObservableProperty]
    public partial string FechaRetiro { get; set; } = string.Empty;

    partial void OnUsuarioSeleccionadoChanged(FilaUsuarioTabla? value)
    {
        if (value is not null)
        {
            UsuarioId = value.UsuarioId;
            UsuarioAccesoId = value.UsuarioId;
        }

        OnPropertyChanged(nameof(ResumenUsuarioRoles));
    }

    [RelayCommand]
    private async Task AbrirFormularioNuevoUsuarioAsync(CancellationToken ct)
    {
        if (!PuedeEditar || MostrarPanelRoles || MostrarModalAcceso)
        {
            return;
        }

        Mensaje = string.Empty;
        if (string.IsNullOrWhiteSpace(FechaAlta))
        {
            FechaAlta = DateOnly.FromDateTime(TimeProvider.System.GetLocalNow().DateTime).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        MostrarModalNuevoUsuario = true;
        await CargarRolesDisponiblesAsync(ct);
    }

    [RelayCommand]
    private void CerrarFormularioNuevoUsuario()
    {
        if (!Ocupado)
        {
            ContraseniaInicial = string.Empty;
            MostrarModalNuevoUsuario = false;
        }
    }

    [RelayCommand]
    private async Task AbrirPanelRolesAsync(CancellationToken ct)
    {
        if (!PuedeEditar || MostrarModalNuevoUsuario || MostrarModalAcceso)
        {
            return;
        }

        Mensaje = string.Empty;
        var hoy = DateOnly.FromDateTime(TimeProvider.System.GetLocalNow().DateTime).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (string.IsNullOrWhiteSpace(Desde))
        {
            Desde = hoy;
        }

        if (string.IsNullOrWhiteSpace(FechaRetiro))
        {
            FechaRetiro = hoy;
        }

        OnPropertyChanged(nameof(ResumenUsuarioRoles));
        MostrarPanelRoles = true;
        await CargarRolesDisponiblesAsync(ct);
    }

    [RelayCommand]
    private Task AbrirPanelRolesFilaAsync(FilaUsuarioTabla? fila, CancellationToken ct)
    {
        if (fila is not null)
        {
            UsuarioSeleccionado = fila;
        }

        return AbrirPanelRolesAsync(ct);
    }

    [RelayCommand]
    private void AbrirModalAccesoFila(FilaUsuarioTabla? fila)
    {
        if (!PuedeEditar || !PuedeGestionarAcceso || MostrarModalNuevoUsuario || MostrarPanelRoles)
        {
            return;
        }

        if (fila is not null)
        {
            UsuarioSeleccionado = fila;
        }

        Mensaje = string.Empty;
        CancelarGestionAcceso();
        OnPropertyChanged(nameof(ResumenUsuarioAcceso));
        MostrarModalAcceso = true;
    }

    [RelayCommand]
    private void CerrarModalAcceso()
    {
        if (!Ocupado)
        {
            CancelarGestionAcceso();
            MostrarModalAcceso = false;
        }
    }

    private void AlCambiarBuscadorPersona(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName != nameof(BuscadorSocioPredictivoViewModel.Texto))
        {
            return;
        }

        var texto = BuscadorPersonaNuevoUsuario.Texto;
        IdentificacionPersonaBusqueda = texto;
        if (!string.Equals(texto, _textoPersonaConfirmada, StringComparison.Ordinal))
        {
            PersonaId = string.Empty;
            ResumenPersonaSeleccionada = string.Empty;
            _textoPersonaConfirmada = null;
        }
    }

    private Task SeleccionarPersonaParaUsuarioAsync(OpcionBusquedaSocio opcion)
    {
        if (!PuedeEditar || string.IsNullOrWhiteSpace(opcion.PersonaId))
        {
            return Task.CompletedTask;
        }

        BuscarPersonaParaUsuarioCommand.Cancel();
        _textoPersonaConfirmada = opcion.Identificacion;
        BuscadorPersonaNuevoUsuario.Texto = opcion.Identificacion;
        IdentificacionPersonaBusqueda = opcion.Identificacion;
        PersonaId = opcion.PersonaId;
        ResumenPersonaSeleccionada = $"{opcion.Identificacion} · {opcion.NombreCompleto}";
        return Task.CompletedTask;
    }

    private Task BuscarTextoPersonaParaUsuarioAsync(string texto)
    {
        IdentificacionPersonaBusqueda = texto;
        if (texto.Length == 0)
        {
            PersonaId = string.Empty;
            ResumenPersonaSeleccionada = string.Empty;
            _textoPersonaConfirmada = null;
            return Task.CompletedTask;
        }

        return BuscarPersonaParaUsuarioCommand.ExecuteAsync(null);
    }

    [RelayCommand]
    private async Task BuscarPersonaParaUsuarioAsync(CancellationToken ct)
    {
        var identificacionConsultada = IdentificacionPersonaBusqueda;
        if (string.IsNullOrWhiteSpace(identificacionConsultada))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese la cédula o pasaporte de la persona.");
            return;
        }

        var version = VersionSesion;
        bool PuedeAplicarRespuesta() =>
            !ct.IsCancellationRequested && EsSesionVigente(version)
            && string.Equals(identificacionConsultada, IdentificacionPersonaBusqueda, StringComparison.Ordinal);

        try
        {
            using var llamada = Canal.Cliente<ServicioSocios.ServicioSociosClient>()
                .BuscarPersonaAsync(
                    new BuscarPersonaSolicitud { Identificacion = identificacionConsultada.Trim() },
                    deadline: Canal.CalcularPlazoUtc(TimeSpan.FromSeconds(10)),
                    cancellationToken: ct);
            var respuesta = await llamada.ResponseAsync;
            if (!PuedeAplicarRespuesta())
            {
                return;
            }

            if (!respuesta.Exito || !respuesta.Encontrada || respuesta.Persona is null)
            {
                PublicarAviso(TipoNotificacion.Error, respuesta.Error?.Mensaje ?? "No se encontró una persona con esa identificación.");
                return;
            }

            _textoPersonaConfirmada = respuesta.Persona.Identificacion is { Length: > 0 } identificacion
                ? identificacion
                : BuscadorPersonaNuevoUsuario.Texto;
            if (respuesta.Persona.Identificacion is { Length: > 0 } identificacionConfirmada)
            {
                BuscadorPersonaNuevoUsuario.Texto = identificacionConfirmada;
                IdentificacionPersonaBusqueda = identificacionConfirmada;
            }
            PersonaId = respuesta.Persona.PersonaId;
            ResumenPersonaSeleccionada = $"{respuesta.Persona.Identificacion} · {respuesta.Persona.Nombres} {respuesta.Persona.Apellidos}".Trim();
            PublicarAviso(TipoNotificacion.Exito, $"Persona localizada: {ResumenPersonaSeleccionada}");
        }
        catch (OperationCanceledException)
        {
            // Cancelación cooperativa
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            if (PuedeAplicarRespuesta())
            {
                Trace.TraceWarning("No se pudo consultar la persona: {0}", ex.GetType().Name);
                PublicarAviso(TipoNotificacion.Error, "No se pudo consultar la persona. Verifique la conexión e intente nuevamente.");
            }
        }
    }

    [RelayCommand]
    private void AgregarRolInicial()
    {
        if (RolInicialSeleccionado is null)
        {
            PublicarAviso(TipoNotificacion.Error, "Seleccione un rol del listado antes de agregarlo.");
            return;
        }

        var fechaInicio = string.IsNullOrWhiteSpace(FechaAlta)
            ? DateOnly.FromDateTime(TimeProvider.System.GetLocalNow().DateTime).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            : FechaAlta.Trim();
        var linea = $"{RolInicialSeleccionado.RolId};{fechaInicio};";
        var existentes = RolesInicialesTexto.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (existentes.Any(l => l.StartsWith(RolInicialSeleccionado.RolId + ";", StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        RolesInicialesTexto = string.IsNullOrWhiteSpace(RolesInicialesTexto)
            ? linea
            : $"{RolesInicialesTexto.TrimEnd()}{Environment.NewLine}{linea}";
    }

    private async Task CargarRolesDisponiblesAsync(CancellationToken ct)
    {
        if (RolesDisponibles.Count > 0 || UsuarioActualId is null)
        {
            return;
        }

        var version = VersionSesion;
        try
        {
            using var llamada = Canal.Cliente<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>()
                .ConsultarRolesAsync(
                    new ConsultarRolesSolicitud { FiltroTexto = string.Empty },
                    deadline: Canal.CalcularPlazoUtc(TimeSpan.FromSeconds(10)),
                    cancellationToken: ct);
            var respuesta = await llamada.ResponseAsync;
            if (ct.IsCancellationRequested || !EsSesionVigente(version) || !respuesta.Exito)
            {
                return;
            }

            RolesDisponibles.Clear();
            foreach (var rol in respuesta.Roles.OrderBy(r => r.Nombre, StringComparer.OrdinalIgnoreCase))
            {
                RolesDisponibles.Add(new OpcionRolUsuario(rol.RolId, rol.Nombre));
            }

            if (RolSeleccionado is null && RolesDisponibles.Count > 0)
            {
                RolSeleccionado = RolesDisponibles.FirstOrDefault(r => string.Equals(r.RolId, RolId, StringComparison.OrdinalIgnoreCase))
                    ?? RolesDisponibles[0];
            }

            if (RolInicialSeleccionado is null && RolesDisponibles.Count > 0)
            {
                RolInicialSeleccionado = RolesDisponibles[0];
            }
        }
        catch (OperationCanceledException)
        {
            // Cancelación cooperativa
        }
        catch (InvalidOperationException) when (Canal.SesionBloqueada)
        {
        }
        catch (Exception ex)
        {
            if (ct.IsCancellationRequested)
            {
                return;
            }

            Trace.TraceWarning("No se pudo cargar el catálogo de roles: {0}", ex.GetType().Name);
            if (EsSesionVigente(version))
            {
                PublicarAviso(TipoNotificacion.Advertencia, "No se pudo cargar el catálogo de roles. Reabra el panel para reintentar.");
            }
        }
    }

    [RelayCommand]
    private void CerrarPanelRoles()
    {
        if (!Ocupado)
        {
            MostrarPanelRoles = false;
        }
    }

    [RelayCommand]
    private async Task CrearUsuarioAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return;
        }

        if (!Id(PersonaId, out var persona) || string.IsNullOrWhiteSpace(NombreUsuario)
            || string.IsNullOrEmpty(ContraseniaInicial) || !Fecha(FechaAlta, out var alta))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese el identificador de la persona, nombre, clave inicial y fecha de alta válida (aaaa-MM-dd).");
            return;
        }

        var solicitud = new CrearUsuarioSolicitud
        {
            PersonaId = persona,
            NombreUsuario = NombreUsuario.Trim(),
            SegundoFactorActivo = SegundoFactorActivo,
            FechaAlta = alta,
        };
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var linea in RolesInicialesTexto.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var partes = linea.Split(';', StringSplitOptions.TrimEntries);
            if (partes.Length != 3 || !Id(partes[0], out var rol) || !ids.Add(rol) || !Vigencia(partes[1], partes[2], out var desde, out var hasta))
            {
                PublicarAviso(TipoNotificacion.Error, "Ingrese cada rol una sola vez como identificador;aaaa-MM-dd;aaaa-MM-dd. La fecha final puede quedar vacía y debe ser posterior o igual al inicio.");
                return;
            }

            solicitud.Roles.Add(new AsignacionRolSolicitudItem { RolId = rol, Desde = desde, Hasta = hasta });
        }

        if (solicitud.Roles.Count == 0)
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese al menos un rol inicial con su vigencia.");
            return;
        }

        solicitud.ContraseniaInicial = ContraseniaInicial;
        var generacion = GeneracionConsultaActual;
        string? usuarioParaReconsulta = null;
        try
        {
            await EjecutarEscrituraAsync(
                "D13.CrearUsuario",
                async (id, token) =>
                {
                    solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                    using var llamada = Canal.Cliente<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>()
                        .CrearUsuarioAsync(solicitud, deadline: Canal.CalcularPlazoUtc(TimeSpan.FromSeconds(15)), cancellationToken: token);
                    return await llamada.ResponseAsync.ConfigureAwait(false);
                },
                r => r.Exito ? null : r.Error ?? new Error { Mensaje = "El servidor no confirmó la operación." },
                r =>
                {
                    if (_filtroUsuariosAplicado.Length == 0)
                    {
                        RegistrarUsuarioEnTabla(r);
                    }
                    else
                    {
                        usuarioParaReconsulta = r.UsuarioId;
                    }
                    LimpiarFormulario();
                    UsuarioId = r.UsuarioId;
                    MostrarModalNuevoUsuario = false;
                    PublicarAviso(TipoNotificacion.Exito, $"Usuario creado. Identificador: {r.UsuarioId}");
                },
                ct,
                () => ContraseniaInicial = string.Empty);
            if (usuarioParaReconsulta is not null && generacion == GeneracionConsultaActual && !ct.IsCancellationRequested)
            {
                await ConsultarUsuariosAsync(_filtroUsuariosAplicado, ct, usuarioParaReconsulta);
            }
        }
        finally
        {
            solicitud.ContraseniaInicial = string.Empty;
        }
    }

    [RelayCommand]
    private async Task AsignarRolAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return;
        }

        if (!Id(UsuarioId, out var usuario) || !Id(RolId, out var rol) || !Vigencia(Desde, Hasta, out var desde, out var hasta))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese los identificadores de usuario y rol y una vigencia válida (aaaa-MM-dd). La fecha final es opcional.");
            return;
        }

        var solicitud = new AsignarRolSolicitud { UsuarioId = usuario, RolId = rol, Desde = desde, Hasta = hasta };
        var asignado = false;
        await EjecutarEscrituraAsync(
            "D13.AsignarRol",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>()
                    .AsignarRolAsync(solicitud, deadline: Canal.CalcularPlazoUtc(TimeSpan.FromSeconds(15)), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            r => r.Exito ? null : r.Error ?? new Error { Mensaje = "El servidor no confirmó la operación." },
            _ =>
            {
                asignado = true;
                MostrarPanelRoles = false;
                PublicarAviso(TipoNotificacion.Exito, "Rol asignado al usuario.");
            },
            ct);
        if (asignado && !ct.IsCancellationRequested)
        {
            await ConsultarUsuariosAsync(_filtroUsuariosAplicado, ct, usuario);
        }
    }

    [RelayCommand]
    private async Task RetirarRolAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return;
        }

        if (!Id(UsuarioId, out var usuario) || !Id(RolId, out var rol) || !Fecha(FechaRetiro, out var fecha))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese los identificadores de usuario y rol y una fecha de retiro válida (aaaa-MM-dd).");
            return;
        }

        var solicitud = new RetirarRolSolicitud { UsuarioId = usuario, RolId = rol, FechaRetiro = fecha };
        var retirado = false;
        await EjecutarEscrituraAsync(
            "D13.RetirarRol",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>()
                    .RetirarRolAsync(solicitud, deadline: Canal.CalcularPlazoUtc(TimeSpan.FromSeconds(15)), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            r => r.Exito ? null : r.Error ?? new Error { Mensaje = "El servidor no confirmó la operación." },
            _ =>
            {
                retirado = true;
                MostrarPanelRoles = false;
                PublicarAviso(TipoNotificacion.Exito, "Retiro de rol registrado.");
            },
            ct);
        if (retirado && !ct.IsCancellationRequested)
        {
            await ConsultarUsuariosAsync(_filtroUsuariosAplicado, ct, usuario);
        }
    }

    [RelayCommand]
    private void PrepararDesbloqueo() => PrepararGestionAcceso(AccionAccesoUsuarioContrato.AccionAccesoUsuarioDesbloquear);

    [RelayCommand]
    private void PrepararBaja() => PrepararGestionAcceso(AccionAccesoUsuarioContrato.AccionAccesoUsuarioDarDeBaja);

    private void PrepararGestionAcceso(AccionAccesoUsuarioContrato accion)
    {
        if (!PuedeGestionarAcceso || !PuedeEditar || UsuarioActualId is null || HayConfirmacionAcceso)
        {
            return;
        }

        if (!Id(UsuarioAccesoId, out var usuario))
        {
            PublicarAviso(TipoNotificacion.Error, "Seleccione una cuenta o ingrese un identificador de usuario válido.");
            return;
        }

        var fecha = string.Empty;
        var darDeBaja = accion == AccionAccesoUsuarioContrato.AccionAccesoUsuarioDarDeBaja;
        if (darDeBaja && !Fecha(FechaBajaAcceso, out fecha))
        {
            PublicarAviso(TipoNotificacion.Error, "Seleccione la fecha efectiva de baja.");
            return;
        }

        Mensaje = string.Empty;
        _accesoPendiente = new GestionarAccesoUsuarioSolicitud { Accion = accion, UsuarioId = usuario, FechaBaja = fecha };
        var codigo = _usuariosEnTabla.Find(fila => string.Equals(fila.UsuarioId, usuario, StringComparison.OrdinalIgnoreCase))?.Codigo;
        var cuenta = string.IsNullOrWhiteSpace(codigo) ? usuario : $"{codigo} ({usuario})";
        ConfirmacionAcceso = darDeBaja
            ? $"Dar de baja definitiva a {cuenta} con fecha {fecha}. El servicio cerrará sus roles y sesiones vigentes."
            : $"Desbloquear a {cuenta}. El servicio reiniciará los intentos fallidos y revocará sus sesiones abiertas.";
    }

    [RelayCommand]
    private void CancelarGestionAcceso()
    {
        _accesoPendiente = null;
        ConfirmacionAcceso = string.Empty;
    }

    [RelayCommand]
    private Task ConfirmarGestionAccesoAsync(CancellationToken ct)
    {
        if (!PuedeGestionarAcceso || !PuedeEditar || UsuarioActualId is null || _accesoPendiente is not { } solicitud)
        {
            return Task.CompletedTask;
        }

        CancelarGestionAcceso();
        return EjecutarEscrituraAsync(
            "D13.GestionarAccesoUsuario",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>()
                    .GestionarAccesoUsuarioAsync(solicitud, deadline: Canal.CalcularPlazoUtc(TimeSpan.FromSeconds(15)), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            respuesta => respuesta.Exito ? null : respuesta.Error ?? new Error { Mensaje = "El servidor no confirmó el cambio de acceso." },
            respuesta =>
            {
                var estado = TextoEstadoCuenta(respuesta.Estado);
                var indice = _usuariosEnTabla.FindIndex(fila => string.Equals(fila.UsuarioId, respuesta.UsuarioId, StringComparison.OrdinalIgnoreCase));
                if (indice >= 0)
                {
                    _usuariosEnTabla[indice] = _usuariosEnTabla[indice] with
                    {
                        Estado = estado,
                        Activo = respuesta.Estado == "ACTIVO",
                        Bloqueado = respuesta.Estado == "BLOQUEADO",
                    };
                    PaginadorUsuarios.EstablecerFuente(_usuariosEnTabla);
                }

                FechaBajaAcceso = string.Empty;
                MostrarModalAcceso = false;
                PublicarAviso(TipoNotificacion.Exito, $"Acceso actualizado. Cuenta: {respuesta.NombreUsuario}. Estado: {estado}. Sesiones cerradas: {respuesta.SesionesCerradas}.");
            },
            ct);
    }

    /// <inheritdoc />
    protected override void AlCambiarUsuario()
    {
        base.AlCambiarUsuario();
        CancelarConsultaUsuarios();
        EstablecerAutorizacionAcceso(false);
        MostrarModalNuevoUsuario = false;
        MostrarPanelRoles = false;
        MostrarModalAcceso = false;
        TextoBusqueda = string.Empty;
        _filtroUsuariosAplicado = string.Empty;
        LimpiarListadoConsultaUsuarios();
        PaginadorUsuarios.RefrescarFuente(_usuariosEnTabla);
    }

    /// <inheritdoc />
    protected override void LimpiarFormulario()
    {
        PersonaId = NombreUsuario = ContraseniaInicial = FechaAlta = RolesInicialesTexto = string.Empty;
        IdentificacionPersonaBusqueda = ResumenPersonaSeleccionada = string.Empty;
        _textoPersonaConfirmada = null;
        BuscadorPersonaNuevoUsuario.Texto = string.Empty;
        UsuarioId = RolId = Desde = Hasta = FechaRetiro = string.Empty;
        SegundoFactorActivo = false;
        UsuarioAccesoId = FechaBajaAcceso = string.Empty;
        CancelarGestionAcceso();
    }

    private void RegistrarUsuarioEnTabla(CrearUsuarioRespuesta respuesta)
    {
        var fila = new FilaUsuarioTabla(
            respuesta.UsuarioId,
            respuesta.NombreUsuario,
            Nombres: null,
            string.Join(", ", respuesta.Roles.Select(rol => rol.RolId)),
            UltimoAcceso: null,
            TextoEstadoCuenta(respuesta.Estado),
            Activo: respuesta.Estado == "ACTIVO",
            Bloqueado: respuesta.Estado == "BLOQUEADO");
        _usuariosEnTabla.RemoveAll(u => string.Equals(u.UsuarioId, respuesta.UsuarioId, StringComparison.OrdinalIgnoreCase));
        _usuariosEnTabla.Insert(0, fila);
        PaginadorUsuarios.RefrescarFuente(_usuariosEnTabla);
        UsuarioSeleccionado = fila;
    }

    private static string TextoEstadoCuenta(string estado) => estado switch
    {
        "ACTIVO" => "Activo",
        "BLOQUEADO" => "Bloqueado",
        "BAJA" => "Baja",
        "" => "No informado",
        _ => estado,
    };

    private static bool Id(string texto, out string id)
    {
        var valido = Guid.TryParseExact(texto.Trim(), "D", out var valor) && valor != Guid.Empty;
        id = valido ? valor.ToString("D") : string.Empty;
        return valido;
    }

    private static bool Fecha(string texto, out string fecha)
    {
        var valido = DateOnly.TryParseExact(texto.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var valor);
        fecha = valido ? valor.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : string.Empty;
        return valido;
    }

    private static bool Vigencia(string inicio, string fin, out string desde, out string hasta)
    {
        hasta = string.Empty;
        if (!Fecha(inicio, out desde))
        {
            return false;
        }

        return string.IsNullOrWhiteSpace(fin) || (Fecha(fin, out hasta) && string.CompareOrdinal(hasta, desde) >= 0);
    }

    /// <summary>Resumen de la referencia usada en la operación.</summary>
    public string ResumenUsuarioAcceso => string.IsNullOrWhiteSpace(UsuarioAccesoId)
        ? "Seleccione un usuario en la tabla."
        : UsuarioSeleccionado is { } fila && fila.UsuarioId == UsuarioAccesoId
            ? string.IsNullOrWhiteSpace(fila.Nombres) ? fila.Codigo : $"{fila.Codigo} · {fila.Nombres}"
            : "Usuario seleccionado para gestión de acceso.";

}
