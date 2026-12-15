using System.Data.Common;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Dominio.Comun;

using SICAFIN.Dominio.ControlAcceso;


namespace SICAFIN.Aplicacion.ControlAcceso;

/// <summary>Rol y vigencia solicitados al crear un usuario.</summary>
public sealed record AsignacionRolSolicitada(
    Guid RolId,
    DateOnly Desde,
    DateOnly? Hasta);

/// <summary>Permiso y tope monetario en centavos al crear un rol.</summary>
public sealed record PermisoRolSolicitado(
    string Permiso,
    long MontoLimiteCentavos);

/// <summary>Comando de creación de usuario con contraseña inicial y roles compatibles.</summary>
public sealed record CrearUsuarioComando(
    Guid ComandoId,
    Guid PersonaId,
    string NombreUsuario,
    string ContraseniaInicial,
    bool SegundoFactorActivo,
    DateOnly? FechaAlta,
    IReadOnlyList<AsignacionRolSolicitada> Roles);

/// <summary>Comando de asignación de un rol adicional a un usuario existente.</summary>
public sealed record AsignarRolComando(
    Guid ComandoId,
    Guid UsuarioId,
    Guid RolId,
    DateOnly Desde,
    DateOnly? Hasta);

/// <summary>Comando de retiro de rol registrando fecha de fin (Flujo 1a).</summary>
public sealed record RetirarRolComando(
    Guid ComandoId,
    Guid UsuarioId,
    Guid RolId,
    DateOnly FechaRetiro);

/// <summary>Comando de creación de rol institucional con permisos e incompatibilidades (Flujo 1b).</summary>
public sealed record CrearRolComando(
    Guid ComandoId,
    string Nombre,
    IReadOnlyList<PermisoRolSolicitado> Permisos,
    IReadOnlyList<Guid> RolesIncompatiblesId);

/// <summary>Comando de registro de suplencia temporal del Representante Legal como Oficial de Cumplimiento (Flujo 1c).</summary>
public sealed record RegistrarSuplenciaComando(
    Guid ComandoId,
    Guid UsuarioSuplenteId,
    Guid RolTitularId,
    Guid RolSuplidoId,
    Guid? ResolucionOrganoControlId,
    DateOnly Desde,
    DateOnly Hasta,
    string Motivo,
    bool OmitirAsignacionRol = false);

/// <summary>Comando de cierre atómico de suplencia vigente (<c>FINALIZADA</c> o <c>REVOCADA</c>).</summary>
public sealed record CerrarSuplenciaComando(
    Guid ComandoId,
    Guid SuplenciaRolId,
    string NuevoEstadoTexto,
    DateOnly FechaCierre);

/// <summary>Proyección sin tipos de dominio de una asignación de rol en <c>aud_usuario_rol</c>.</summary>
public sealed record AsignacionRolDto(
    Guid UsuarioId,
    Guid RolId,
    DateOnly Desde,
    DateOnly? Hasta,
    Guid AsignadoPor);

/// <summary>Proyección idempotente sin secretos del usuario creado en <c>aud_usuario</c>.</summary>
public sealed record UsuarioCreadoDto(
    Guid UsuarioId,
    Guid PersonaId,
    string NombreUsuario,
    string Estado,
    DateOnly FechaAlta,
    IReadOnlyList<AsignacionRolDto> Roles);

/// <summary>Proyección libre de dominio de un permiso asignado a un rol.</summary>
public sealed record PermisoRolDto(
    string Permiso,
    long MontoLimiteCentavos);

/// <summary>Proyección libre de dominio del rol creado.</summary>
public sealed record RolCreadoDto(
    Guid RolId,
    string Nombre,
    IReadOnlyList<PermisoRolDto> Permisos,
    IReadOnlyList<Guid> RolesIncompatiblesId);

/// <summary>Proyección libre de dominio de la suplencia temporal registrada.</summary>
public sealed record SuplenciaRegistradaDto(
    Guid SuplenciaRolId,
    Guid UsuarioSuplenteId,
    Guid RolTitularId,
    Guid RolSuplidoId,
    DateOnly Desde,
    DateOnly Hasta,
    string Estado,
    int DiasHabiles);

/// <summary>Proyección libre de dominio del cierre atómico de suplencia.</summary>
public sealed record SuplenciaCerradaDto(
    Guid SuplenciaRolId,
    string Estado,
    DateOnly FechaCierre,
    DateOnly? RolSuplidoHasta);

/// <summary>
/// Caso de uso Administrar usuarios y roles:
/// gestiona usuarios, roles, compatibilidades RBAC, retiro de roles y suplencia temporal del
/// Oficial de Cumplimiento bajo unidades de trabajo <c>BEGIN IMMEDIATE … COMMIT</c>.
/// </summary>
public sealed class ServicioAdministrarUsuariosYRoles
{
    private const string OperacionCrearUsuario = "D13.CrearUsuario";
    private const string OperacionAsignarRol = "D13.AsignarRol";
    private const string OperacionRetirarRol = "D13.RetirarRol";
    private const string OperacionCrearRol = "D13.CrearRol";
    private const string OperacionRegistrarSuplencia = "D13.RegistrarSuplencia";
    private const string OperacionCerrarSuplencia = "D13.CerrarSuplencia";

    private const string TablaUsuario = "aud_usuario";
    private const string TablaUsuarioRol = "aud_usuario_rol";
    private const string TablaRol = "aud_rol";
    private const string TablaSuplenciaRol = "aud_suplencia_rol";

    private const string CodigoPlazoSuplenciaOc = "PLAZO_SUPLENCIA_OC";
    private const string UnidadDiasTermino = "DIAS_TERMINO";

    private readonly IUnidadDeTrabajo _unidadDeTrabajo;
    private readonly IUsuarioAdministracionRepositorio _usuarios;
    private readonly IRolRepositorio _roles;
    private readonly ISuplenciaRolRepositorio _suplencias;
    private readonly ISesionUsuarioRepositorio _sesiones;
    private readonly IParametrosVigentes _parametrosVigentes;
    private readonly IDerivadorClaves _derivadorClaves;
    private readonly ISesion _sesion;
    private readonly TimeProvider _reloj;
    private readonly ITraductorErrores _traductorErrores;

    /// <summary>Inicializa el servicio de administración de usuarios, roles y suplencias OC.</summary>
    public ServicioAdministrarUsuariosYRoles(
        IUnidadDeTrabajo unidadDeTrabajo,
        IUsuarioAdministracionRepositorio usuarios,
        IRolRepositorio roles,
        ISuplenciaRolRepositorio suplencias,
        ISesionUsuarioRepositorio sesiones,
        IParametrosVigentes parametrosVigentes,
        IDerivadorClaves derivadorClaves,
        ISesion sesion,
        TimeProvider reloj,
        ITraductorErrores traductorErrores)
    {
        ArgumentNullException.ThrowIfNull(unidadDeTrabajo);
        ArgumentNullException.ThrowIfNull(usuarios);
        ArgumentNullException.ThrowIfNull(roles);
        ArgumentNullException.ThrowIfNull(suplencias);
        ArgumentNullException.ThrowIfNull(sesiones);
        ArgumentNullException.ThrowIfNull(parametrosVigentes);
        ArgumentNullException.ThrowIfNull(derivadorClaves);
        ArgumentNullException.ThrowIfNull(sesion);
        ArgumentNullException.ThrowIfNull(reloj);
        ArgumentNullException.ThrowIfNull(traductorErrores);

        _unidadDeTrabajo = unidadDeTrabajo;
        _usuarios = usuarios;
        _roles = roles;
        _suplencias = suplencias;
        _sesiones = sesiones;
        _parametrosVigentes = parametrosVigentes;
        _derivadorClaves = derivadorClaves;
        _sesion = sesion;
        _reloj = reloj;
        _traductorErrores = traductorErrores;
    }

    /// <summary>Ejecuta <see cref="CrearUsuario"/> devolviendo una respuesta libre de tipos de dominio.</summary>
    public async Task<RespuestaAplicacion<UsuarioCreadoDto>> CrearUsuarioParaServicio(
        CrearUsuarioComando comando,
        CancellationToken ct = default) =>
        RespuestaAplicacion.Desde(await CrearUsuario(comando, ct).ConfigureAwait(false));

    /// <summary>Ejecuta <see cref="AsignarRol"/> devolviendo una respuesta libre de tipos de dominio.</summary>
    public async Task<RespuestaAplicacion<AsignacionRolDto>> AsignarRolParaServicio(
        AsignarRolComando comando,
        CancellationToken ct = default) =>
        RespuestaAplicacion.Desde(await AsignarRol(comando, ct).ConfigureAwait(false));

    /// <summary>Ejecuta <see cref="RetirarRol"/> devolviendo una respuesta libre de tipos de dominio.</summary>
    public async Task<RespuestaAplicacion<AsignacionRolDto>> RetirarRolParaServicio(
        RetirarRolComando comando,
        CancellationToken ct = default) =>
        RespuestaAplicacion.Desde(await RetirarRol(comando, ct).ConfigureAwait(false));

    /// <summary>Ejecuta <see cref="CrearRol"/> devolviendo una respuesta libre de tipos de dominio.</summary>
    public async Task<RespuestaAplicacion<RolCreadoDto>> CrearRolParaServicio(
        CrearRolComando comando,
        CancellationToken ct = default) =>
        RespuestaAplicacion.Desde(await CrearRol(comando, ct).ConfigureAwait(false));

    /// <summary>Ejecuta <see cref="RegistrarSuplencia"/> devolviendo una respuesta libre de tipos de dominio.</summary>
    public async Task<RespuestaAplicacion<SuplenciaRegistradaDto>> RegistrarSuplenciaParaServicio(
        RegistrarSuplenciaComando comando,
        CancellationToken ct = default) =>
        RespuestaAplicacion.Desde(await RegistrarSuplencia(comando, ct).ConfigureAwait(false));

    /// <summary>Ejecuta <see cref="CerrarSuplencia"/> devolviendo una respuesta libre de tipos de dominio.</summary>
    public async Task<RespuestaAplicacion<SuplenciaCerradaDto>> CerrarSuplenciaParaServicio(
        CerrarSuplenciaComando comando,
        CancellationToken ct = default) =>
        RespuestaAplicacion.Desde(await CerrarSuplencia(comando, ct).ConfigureAwait(false));

    /// <summary>Crea un usuario activo con clave Argon2id y sus roles iniciales compatibles.</summary>
    public async Task<Resultado<UsuarioCreadoDto>> CrearUsuario(
        CrearUsuarioComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (ValidarComandoYSesion(comando.ComandoId) is { EsFallo: true } sesionInvalida)
        {
            return sesionInvalida.Error;
        }

        var actorId = _sesion.UsuarioId!.Value;

        if (comando.PersonaId == Guid.Empty)
        {
            return Error.Funcional("E-AUD-010", "La persona asociada al usuario es obligatoria.");
        }

        if (string.IsNullOrWhiteSpace(comando.NombreUsuario) || comando.NombreUsuario.Trim().Length > 50)
        {
            return Error.Funcional(
                "E-AUD-010",
                "El nombre de usuario es obligatorio y no puede superar 50 caracteres.");
        }

        if (string.IsNullOrWhiteSpace(comando.ContraseniaInicial) || comando.ContraseniaInicial.Length > 256)
        {
            return Error.Funcional(
                "E-SEG-CREDENCIALES",
                "La contraseña inicial es obligatoria y no puede superar 256 caracteres.");
        }

        if (comando.Roles is null || comando.Roles.Count == 0)
        {
            return Error.Funcional(
                "E-AUD-014",
                "Debe asignar al menos un rol inicial al crear el usuario.");
        }

        var rolesVistos = new HashSet<Guid>();
        foreach (var rolSolicitado in comando.Roles)
        {
            if (rolSolicitado.RolId == Guid.Empty)
            {
                return Error.Funcional("E-AUD-014", "Cada rol inicial debe tener un identificador válido.");
            }

            if (!rolesVistos.Add(rolSolicitado.RolId))
            {
                return Error.Funcional(
                    "E-DAT-006",
                    "No se permite repetir el mismo rol en la creación de un usuario.");
            }
        }

        var previoSinBloqueo = await _unidadDeTrabajo.YaProcesado(
            comando.ComandoId,
            OperacionCrearUsuario,
            ct).ConfigureAwait(false);
        if (previoSinBloqueo.EsFallo)
        {
            return previoSinBloqueo.Error;
        }

        if (previoSinBloqueo.Valor is { } existenteSinBloqueo)
        {
            return ResolverIdempotenciaCrearUsuario(existenteSinBloqueo, comando);
        }

        // Pre-verificar autorización en solo lectura antes de derivar Argon2id (64 MiB) y abrir BEGIN IMMEDIATE.
        if (!await _usuarios.EsAdministradorVigente(actorId, ct).ConfigureAwait(false))
        {
            return Error.Funcional(
                "E-SEG-PERMISO-DENEGADO",
                "No cuenta con autorización vigente para administrar usuarios o roles.");
        }

        // Derivar Argon2id antes de tomar BEGIN IMMEDIATE para no retener el bloqueo de escritor.
        var hashClave = _derivadorClaves.Derivar(comando.ContraseniaInicial);

        var tx = await _unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
        try
        {
            var previo = await tx.YaProcesado(
                comando.ComandoId,
                OperacionCrearUsuario,
                TablaUsuario,
                ct).ConfigureAwait(false);
            if (previo.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return previo.Error;
            }

            if (previo.Valor is { } existente)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return ResolverIdempotenciaCrearUsuario(existente, comando);
            }

            var autorizado = await VerificarAutorizacionAdministrativa(tx, actorId, ct).ConfigureAwait(false);
            if (autorizado.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return autorizado.Error;
            }

            var esPersonaNatural = await _usuarios.EsPersonaNatural(tx, comando.PersonaId, ct).ConfigureAwait(false);
            if (esPersonaNatural is null)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional(
                    "E-PER-001",
                    "La persona indicada no se encuentra registrada para crear el usuario.");
            }

            var usuarioExistente = await _usuarios.ObtenerPorNombreUsuario(tx, comando.NombreUsuario, ct).ConfigureAwait(false);
            if (usuarioExistente is not null)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional(
                    "E-AUD-010",
                    "Ya existe un usuario registrado con ese nombre de usuario.");
            }

            var fechaAlta = comando.FechaAlta ?? RelojNegocio.FechaActual(_reloj);
            var usuarioId = Guid.CreateVersion7();
            var creacion = Usuario.Crear(
                usuarioId,
                comando.PersonaId,
                comando.NombreUsuario,
                hashClave,
                fechaAlta,
                esPersonaNatural.Value,
                comando.SegundoFactorActivo);
            if (creacion.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return creacion.Error;
            }

            var usuario = creacion.Valor;

            foreach (var rolSolicitado in comando.Roles)
            {
                var rol = await _roles.ObtenerPorId(tx, rolSolicitado.RolId, ct).ConfigureAwait(false);
                if (rol is null)
                {
                    await tx.Deshacer(ct).ConfigureAwait(false);
                    return Error.Funcional(
                        "E-AUD-011",
                        "Uno de los roles seleccionados no existe en el catálogo.");
                }

                // Evaluar Rol.puede como verificación explícita antes de asignar.
                foreach (var permiso in rol.Permisos)
                {
                    _ = rol.Puede(permiso.Permiso, permiso.MontoLimite);
                }

                var asignacion = usuario.AsignarRol(
                    rol.RolId,
                    rolSolicitado.Desde,
                    rolSolicitado.Hasta,
                    actorId,
                    rol.RolesIncompatibles.ToHashSet());
                if (asignacion.EsFallo)
                {
                    await tx.Deshacer(ct).ConfigureAwait(false);
                    return asignacion.Error;
                }
            }

            await _usuarios.Insertar(tx, usuario, ct).ConfigureAwait(false);
            foreach (var asignacion in usuario.AsignacionesRol)
            {
                await _usuarios.GuardarAsignacionRol(tx, usuario.UsuarioId, asignacion, ct).ConfigureAwait(false);
            }

            var asignaciones = usuario.AsignacionesRol
                .Select(a => MapearAsignacionDto(usuario.UsuarioId, a))
                .ToArray();

            var resultadoDto = new UsuarioCreadoDto(
                usuario.UsuarioId,
                usuario.PersonaId,
                usuario.NombreUsuario,
                usuario.EstadoComoTexto(),
                usuario.FechaAlta,
                asignaciones);

            return await tx.Confirmar(
                comando.ComandoId,
                OperacionCrearUsuario,
                TablaUsuario,
                usuario.UsuarioId.ToString("D"),
                resultadoDto,
                ct).ConfigureAwait(false);
        }
        catch (DbException ex)
        {
            await tx.Deshacer(ct).ConfigureAwait(false);
            return _traductorErrores.Traducir(ex);
        }
        finally
        {
            await tx.DisposeAsync().ConfigureAwait(false);
        }
    }

    /// <summary>Asigna un rol con vigencia a un usuario existente validando segregación y suplencia OC.</summary>
    public async Task<Resultado<AsignacionRolDto>> AsignarRol(
        AsignarRolComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (ValidarComandoYSesion(comando.ComandoId) is { EsFallo: true } sesionInvalida)
        {
            return sesionInvalida.Error;
        }

        if (comando.UsuarioId == Guid.Empty || comando.RolId == Guid.Empty)
        {
            return Error.Funcional("E-AUD-014", "El usuario y el rol son obligatorios.");
        }

        var actorId = _sesion.UsuarioId!.Value;
        var tx = await _unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
        try
        {
            var previo = await tx.YaProcesado(
                comando.ComandoId,
                OperacionAsignarRol,
                TablaUsuarioRol,
                ct).ConfigureAwait(false);
            if (previo.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return previo.Error;
            }

            if (previo.Valor is { } existente)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                var recuperado = existente.Como<AsignacionRolDto>();
                return recuperado.UsuarioId == comando.UsuarioId && recuperado.RolId == comando.RolId
                    ? recuperado
                    : Error.Funcional(
                        "E-COM-IDEMPOTENCIA-CONFLICTO",
                        "El identificador del comando ya fue utilizado para otra asignación.");
            }

            var autorizado = await VerificarAutorizacionAdministrativa(tx, actorId, ct).ConfigureAwait(false);
            if (autorizado.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return autorizado.Error;
            }

            var usuario = await _usuarios.ObtenerPorId(tx, comando.UsuarioId, ct).ConfigureAwait(false);
            if (usuario is null)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional("E-AUD-010", "El usuario indicado no existe.");
            }

            var rol = await _roles.ObtenerPorId(tx, comando.RolId, ct).ConfigureAwait(false);
            if (rol is null)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional("E-AUD-011", "El rol indicado no existe.");
            }

            IReadOnlyCollection<SuplenciaRol>? suplenciasVigentes = null;
            if (comando.RolId == Rol.OficialCumplimientoId)
            {
                suplenciasVigentes = await _suplencias.ListarPorSuplenteYRolSuplido(
                    tx,
                    comando.UsuarioId,
                    comando.RolId,
                    ct).ConfigureAwait(false);
            }

            var asignacion = usuario.AsignarRol(
                comando.RolId,
                comando.Desde,
                comando.Hasta,
                actorId,
                rol.RolesIncompatibles.ToHashSet(),
                suplenciasVigentes);
            if (asignacion.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return asignacion.Error;
            }

            await _usuarios.GuardarAsignacionRol(tx, usuario.UsuarioId, asignacion.Valor, ct).ConfigureAwait(false);
            var dto = MapearAsignacionDto(usuario.UsuarioId, asignacion.Valor);

            return await tx.Confirmar(
                comando.ComandoId,
                OperacionAsignarRol,
                TablaUsuarioRol,
                $"{usuario.UsuarioId:D}|{rol.RolId:D}",
                dto,
                ct).ConfigureAwait(false);
        }
        catch (DbException ex)
        {
            await tx.Deshacer(ct).ConfigureAwait(false);
            return _traductorErrores.Traducir(ex);
        }
        finally
        {
            await tx.DisposeAsync().ConfigureAwait(false);
        }
    }

    /// <summary>Retira un rol del usuario registrando su fecha de cierre (Flujo 1a).</summary>
    public async Task<Resultado<AsignacionRolDto>> RetirarRol(
        RetirarRolComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (ValidarComandoYSesion(comando.ComandoId) is { EsFallo: true } sesionInvalida)
        {
            return sesionInvalida.Error;
        }

        if (comando.UsuarioId == Guid.Empty || comando.RolId == Guid.Empty)
        {
            return Error.Funcional("E-AUD-011", "El usuario y el rol son obligatorios.");
        }

        var actorId = _sesion.UsuarioId!.Value;
        var tx = await _unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
        try
        {
            var previo = await tx.YaProcesado(
                comando.ComandoId,
                OperacionRetirarRol,
                TablaUsuarioRol,
                ct).ConfigureAwait(false);
            if (previo.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return previo.Error;
            }

            if (previo.Valor is { } existente)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                var recuperado = existente.Como<AsignacionRolDto>();
                return recuperado.UsuarioId == comando.UsuarioId && recuperado.RolId == comando.RolId
                    ? recuperado
                    : Error.Funcional(
                        "E-COM-IDEMPOTENCIA-CONFLICTO",
                        "El identificador del comando ya fue utilizado para otro retiro de rol.");
            }

            var autorizado = await VerificarAutorizacionAdministrativa(tx, actorId, ct).ConfigureAwait(false);
            if (autorizado.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return autorizado.Error;
            }

            var usuario = await _usuarios.ObtenerPorId(tx, comando.UsuarioId, ct).ConfigureAwait(false);
            if (usuario is null)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional("E-AUD-010", "El usuario indicado no existe.");
            }

            IReadOnlyCollection<SuplenciaRol>? suplencias = null;
            if (comando.RolId == Rol.OficialCumplimientoId)
            {
                suplencias = await _suplencias.ListarPorSuplenteYRolSuplido(
                    tx,
                    comando.UsuarioId,
                    comando.RolId,
                    ct).ConfigureAwait(false);
            }

            var retiro = usuario.RetirarRol(comando.RolId, comando.FechaRetiro, suplencias);
            if (retiro.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return retiro.Error;
            }

            await _usuarios.ActualizarCierreRol(tx, usuario.UsuarioId, comando.RolId, comando.FechaRetiro, ct).ConfigureAwait(false);
            var dto = MapearAsignacionDto(usuario.UsuarioId, retiro.Valor);

            return await tx.Confirmar(
                comando.ComandoId,
                OperacionRetirarRol,
                TablaUsuarioRol,
                $"{usuario.UsuarioId:D}|{comando.RolId:D}",
                dto,
                ct).ConfigureAwait(false);
        }
        catch (DbException ex)
        {
            await tx.Deshacer(ct).ConfigureAwait(false);
            return _traductorErrores.Traducir(ex);
        }
        finally
        {
            await tx.DisposeAsync().ConfigureAwait(false);
        }
    }

    /// <summary>Crea un rol con permisos e incompatibilidades RBAC (Flujo 1b).</summary>
    public async Task<Resultado<RolCreadoDto>> CrearRol(
        CrearRolComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (ValidarComandoYSesion(comando.ComandoId) is { EsFallo: true } sesionInvalida)
        {
            return sesionInvalida.Error;
        }

        if (comando.Permisos is null)
        {
            return Error.Funcional("E-AUD-019", "La lista de permisos del rol es obligatoria.");
        }

        var actorId = _sesion.UsuarioId!.Value;
        var tx = await _unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
        try
        {
            var previo = await tx.YaProcesado(
                comando.ComandoId,
                OperacionCrearRol,
                TablaRol,
                ct).ConfigureAwait(false);
            if (previo.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return previo.Error;
            }

            if (previo.Valor is { } existente)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return ResolverIdempotenciaCrearRol(existente, comando);
            }

            var autorizado = await VerificarAutorizacionAdministrativa(tx, actorId, ct).ConfigureAwait(false);
            if (autorizado.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return autorizado.Error;
            }

            if (string.IsNullOrWhiteSpace(comando.Nombre))
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional("E-AUD-019", "El nombre del rol es obligatorio.");
            }

            var existenteNombre = await _roles.ObtenerPorNombre(tx, comando.Nombre, ct).ConfigureAwait(false);
            if (existenteNombre is not null)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional("E-AUD-019", "Ya existe un rol registrado con ese nombre.");
            }

            var incompatibles = comando.RolesIncompatiblesId ?? [];
            foreach (var incompatibleId in incompatibles)
            {
                if (incompatibleId == Guid.Empty || await _roles.ObtenerPorId(tx, incompatibleId, ct).ConfigureAwait(false) is null)
                {
                    await tx.Deshacer(ct).ConfigureAwait(false);
                    return Error.Funcional(
                        "E-AUD-019",
                        "Uno de los roles incompatibles indicados no existe en el catálogo.");
                }
            }

            var rolId = Guid.CreateVersion7();
            var creacion = CrearRolSolicitado(rolId, comando);
            if (creacion.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return creacion.Error;
            }

            var rol = creacion.Valor;
            await _roles.Insertar(tx, rol, ct).ConfigureAwait(false);

            var dto = new RolCreadoDto(
                rol.RolId,
                rol.Nombre,
                rol.Permisos.Select(MapearPermisoRolDto).ToArray(),
                rol.RolesIncompatibles.ToArray());

            return await tx.Confirmar(
                comando.ComandoId,
                OperacionCrearRol,
                TablaRol,
                rol.RolId.ToString("D"),
                dto,
                ct).ConfigureAwait(false);
        }
        catch (DbException ex)
        {
            await tx.Deshacer(ct).ConfigureAwait(false);
            return _traductorErrores.Traducir(ex);
        }
        finally
        {
            await tx.DisposeAsync().ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Registra en estado <c>VIGENTE</c> la suplencia temporal del Representante Legal asumiendo
    /// Oficial de Cumplimiento sin requerir aprobación previa (Flujo 1c).
    /// </summary>
    public async Task<Resultado<SuplenciaRegistradaDto>> RegistrarSuplencia(
        RegistrarSuplenciaComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (ValidarComandoYSesion(comando.ComandoId) is { EsFallo: true } sesionInvalida)
        {
            return sesionInvalida.Error;
        }

        var actorId = _sesion.UsuarioId!.Value;

        var previoSinBloqueo = await _unidadDeTrabajo.YaProcesado(
            comando.ComandoId,
            OperacionRegistrarSuplencia,
            ct).ConfigureAwait(false);
        if (previoSinBloqueo.EsFallo)
        {
            return previoSinBloqueo.Error;
        }

        if (previoSinBloqueo.Valor is { } existenteSinBloqueo)
        {
            return ResolverIdempotenciaRegistrarSuplencia(existenteSinBloqueo, comando);
        }

        var parametroPlazo = await _parametrosVigentes.ObtenerVigente(
            CodigoPlazoSuplenciaOc,
            comando.Desde,
            ct).ConfigureAwait(false);

        int? plazoMaximoDiasTermino = null;
        if (parametroPlazo is not null)
        {
            if (!string.Equals(parametroPlazo.Unidad, UnidadDiasTermino, StringComparison.Ordinal))
            {
                return Error.Tecnico(
                    "E-REG-UNIDAD-PARAMETRO",
                    "El parámetro PLAZO_SUPLENCIA_OC no está expresado en días término.");
            }

            if (parametroPlazo.Valor > int.MaxValue || parametroPlazo.Valor < 0)
            {
                return Error.Funcional(
                    "E-REG-007",
                    "El parámetro PLAZO_SUPLENCIA_OC excede el rango numérico válido.");
            }

            plazoMaximoDiasTermino = (int)parametroPlazo.Valor;
        }

        var tx = await _unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
        try
        {
            var previo = await tx.YaProcesado(
                comando.ComandoId,
                OperacionRegistrarSuplencia,
                TablaSuplenciaRol,
                ct).ConfigureAwait(false);
            if (previo.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return previo.Error;
            }

            if (previo.Valor is { } existente)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return ResolverIdempotenciaRegistrarSuplencia(existente, comando);
            }

            var usuarioSuplente = await _usuarios.ObtenerPorId(tx, comando.UsuarioSuplenteId, ct).ConfigureAwait(false);
            if (usuarioSuplente is null)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional("E-AUD-017", "El usuario suplente indicado no existe.");
            }

            if (comando.ResolucionOrganoControlId is { } resolucionId)
            {
                var existeResolucion = await _suplencias.ExisteResolucionOrganoControl(tx, resolucionId, ct).ConfigureAwait(false);
                if (!existeResolucion)
                {
                    await tx.Deshacer(ct).ConfigureAwait(false);
                    return Error.Funcional(
                        "E-AUD-020",
                        "La resolución del órgano de control indicada no existe.");
                }
            }

            var suplenciasExistentes = await _suplencias.ListarPorSuplenteYRolSuplido(
                tx,
                comando.UsuarioSuplenteId,
                comando.RolSuplidoId,
                ct).ConfigureAwait(false);

            var feriadosVigentes = await _suplencias.ListarFeriadosVigentes(
                tx,
                comando.Desde,
                comando.Hasta,
                ct).ConfigureAwait(false);

            var suplenciaId = Guid.CreateVersion7();
            var creacion = SuplenciaRol.Registrar(
                suplenciaId,
                comando.UsuarioSuplenteId,
                comando.RolTitularId,
                comando.RolSuplidoId,
                comando.ResolucionOrganoControlId,
                comando.Desde,
                comando.Hasta,
                comando.Motivo,
                registradoPor: actorId,
                usuarioSuplente.AsignacionesRol,
                suplenciasExistentes,
                plazoMaximoDiasTermino,
                feriadosVigentes);
            if (creacion.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return creacion.Error;
            }

            var suplencia = creacion.Valor;
            await _suplencias.Insertar(tx, suplencia, ct).ConfigureAwait(false);

            if (!comando.OmitirAsignacionRol)
            {
                var incompatibles = await _roles.ObtenerIncompatibles(tx, suplencia.RolSuplidoId, ct).ConfigureAwait(false);
                var asignacion = usuarioSuplente.AsignarRol(
                    suplencia.RolSuplidoId,
                    suplencia.Desde,
                    suplencia.Hasta,
                    actorId,
                    incompatibles,
                    [suplencia]);
                if (asignacion.EsFallo)
                {
                    await tx.Deshacer(ct).ConfigureAwait(false);
                    return asignacion.Error;
                }

                await _usuarios.GuardarAsignacionRol(tx, usuarioSuplente.UsuarioId, asignacion.Valor, ct).ConfigureAwait(false);
            }

            var diasHabiles = SuplenciaRol.ContarDiasHabiles(suplencia.Desde, suplencia.Hasta, feriadosVigentes);
            var dto = new SuplenciaRegistradaDto(
                suplencia.SuplenciaRolId,
                suplencia.UsuarioSuplenteId,
                suplencia.RolTitularId,
                suplencia.RolSuplidoId,
                suplencia.Desde,
                suplencia.Hasta,
                suplencia.EstadoComoTexto(),
                diasHabiles);

            return await tx.Confirmar(
                comando.ComandoId,
                OperacionRegistrarSuplencia,
                TablaSuplenciaRol,
                suplencia.SuplenciaRolId.ToString("D"),
                dto,
                ct).ConfigureAwait(false);
        }
        catch (DbException ex)
        {
            await tx.Deshacer(ct).ConfigureAwait(false);
            return _traductorErrores.Traducir(ex);
        }
        finally
        {
            await tx.DisposeAsync().ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Cierra (<c>FINALIZADA</c> o <c>REVOCADA</c>) una suplencia vigente actualizando atómicamente en
    /// base de datos la vigencia de <c>aud_usuario_rol.hasta</c> (Flujo 1c).
    /// </summary>
    public async Task<Resultado<SuplenciaCerradaDto>> CerrarSuplencia(
        CerrarSuplenciaComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (ValidarComandoYSesion(comando.ComandoId) is { EsFallo: true } sesionInvalida)
        {
            return sesionInvalida.Error;
        }

        if (comando.SuplenciaRolId == Guid.Empty)
        {
            return Error.Funcional("E-AUD-016", "El identificador de la suplencia es obligatorio.");
        }

        var actorId = _sesion.UsuarioId!.Value;
        var tx = await _unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
        try
        {
            var previo = await tx.YaProcesado(
                comando.ComandoId,
                OperacionCerrarSuplencia,
                TablaSuplenciaRol,
                ct).ConfigureAwait(false);
            if (previo.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return previo.Error;
            }

            if (previo.Valor is { } existente)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                var recuperado = existente.Como<SuplenciaCerradaDto>();
                return recuperado.SuplenciaRolId == comando.SuplenciaRolId
                    ? recuperado
                    : Error.Funcional(
                        "E-COM-IDEMPOTENCIA-CONFLICTO",
                        "El identificador del comando ya fue utilizado para cerrar otra suplencia.");
            }

            var suplencia = await _suplencias.ObtenerPorId(tx, comando.SuplenciaRolId, ct).ConfigureAwait(false);
            if (suplencia is null)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional("E-AUD-016", "La suplencia indicada no existe.");
            }

            if (actorId != suplencia.UsuarioSuplenteId)
            {
                var autorizado = await VerificarAutorizacionAdministrativa(tx, actorId, ct).ConfigureAwait(false);
                if (autorizado.EsFallo)
                {
                    await tx.Deshacer(ct).ConfigureAwait(false);
                    return autorizado.Error;
                }
            }

            var estadoNormalizado = comando.NuevoEstadoTexto?.Trim().ToUpperInvariant();
            Resultado cierre;
            if (string.Equals(estadoNormalizado, "FINALIZADA", StringComparison.Ordinal))
            {
                cierre = suplencia.Finalizar(actorId, comando.FechaCierre);
            }
            else if (string.Equals(estadoNormalizado, "REVOCADA", StringComparison.Ordinal))
            {
                cierre = suplencia.Revocar(actorId, comando.FechaCierre);
            }
            else
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional(
                    "E-AUD-016",
                    "Solo se admite cerrar una suplencia hacia FINALIZADA o REVOCADA.");
            }

            if (cierre.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return cierre.Error;
            }

            var usuarioSuplente = await _usuarios.ObtenerPorId(tx, suplencia.UsuarioSuplenteId, ct).ConfigureAwait(false);
            var asignacionVinculada = usuarioSuplente?.AsignacionesRol.FirstOrDefault(a =>
                a.RolId == suplencia.RolSuplidoId
                && a.Desde >= suplencia.Desde
                && a.Desde <= suplencia.Hasta);

            var requiereColapsarFutura = asignacionVinculada is not null
                && asignacionVinculada.Desde > comando.FechaCierre;
            var requiereAcortarActiva = asignacionVinculada is not null
                && asignacionVinculada.Desde <= comando.FechaCierre
                && (asignacionVinculada.Hasta is null || asignacionVinculada.Hasta.Value > comando.FechaCierre);

            if (usuarioSuplente is not null && (requiereColapsarFutura || requiereAcortarActiva))
            {
                var cierreRol = usuarioSuplente.CerrarRolPorSuplencia(suplencia.RolSuplidoId, suplencia);
                if (cierreRol.EsFallo)
                {
                    await tx.Deshacer(ct).ConfigureAwait(false);
                    return cierreRol.Error;
                }
            }

            // ActualizarCierre dispara trg_aud_suplencia_rol__cierre_atomico_rol para asignaciones activas.
            await _suplencias.ActualizarCierre(tx, suplencia, ct).ConfigureAwait(false);

            // Para asignaciones con inicio posterior a fecha_cierre, colapsar explícitamente [fecha_cierre, fecha_cierre] en bitácora.
            if (requiereColapsarFutura)
            {
                await _usuarios.ActualizarVigenciaRol(
                    tx,
                    suplencia.UsuarioSuplenteId,
                    suplencia.RolSuplidoId,
                    comando.FechaCierre,
                    comando.FechaCierre,
                    ct).ConfigureAwait(false);
            }

            var usuarioActualizado = await _usuarios.ObtenerPorId(tx, suplencia.UsuarioSuplenteId, ct).ConfigureAwait(false);
            var rolSuplidoHasta = usuarioActualizado?.AsignacionesRol
                .FirstOrDefault(a =>
                    a.RolId == suplencia.RolSuplidoId
                    && a.Desde >= suplencia.Desde
                    && a.Desde <= suplencia.Hasta)
                ?.Hasta;

            var dto = new SuplenciaCerradaDto(
                suplencia.SuplenciaRolId,
                suplencia.EstadoComoTexto(),
                suplencia.FechaCierre!.Value,
                rolSuplidoHasta);

            return await tx.Confirmar(
                comando.ComandoId,
                OperacionCerrarSuplencia,
                TablaSuplenciaRol,
                suplencia.SuplenciaRolId.ToString("D"),
                dto,
                ct).ConfigureAwait(false);
        }
        catch (DbException ex)
        {
            await tx.Deshacer(ct).ConfigureAwait(false);
            return _traductorErrores.Traducir(ex);
        }
        finally
        {
            await tx.DisposeAsync().ConfigureAwait(false);
        }
    }

    /// <summary>Comprueba que la sesión puede consultar el directorio de usuarios y roles (administración o perfiles operativos que requieren selección de testigos/firmantes).</summary>
    public Task<RespuestaAplicacion<bool>> AutorizarConsultaUsuariosYRoles(CancellationToken ct) =>
        AutorizarConsultaAsync(
            rolesYPermisos => TieneAutorizacionConsultaDirectorioUsuarios(rolesYPermisos)
                ? Resultado.Exito()
                : Error.Funcional(
                    "E-SEG-PERMISO-DENEGADO",
                    "No cuenta con autorización vigente para consultar el directorio de usuarios o roles."),
            ct);

    /// <summary>Comprueba que la sesión puede consultar suplencias (administración o representante legal, excluyendo auditoría).</summary>
    public Task<RespuestaAplicacion<bool>> AutorizarConsultaSuplencias(CancellationToken ct) =>
        AutorizarConsultaAsync(
            rolesYPermisos =>
            {
                var esAdministrador = rolesYPermisos.Roles.Contains(Rol.NombreAdministradorSistema, StringComparer.Ordinal);
                var esSoloAuditor = !esAdministrador
                    && rolesYPermisos.Roles.Contains(Rol.NombreAuditor, StringComparer.Ordinal);
                if (!esSoloAuditor
                    && rolesYPermisos.Roles.Contains(Rol.NombreRepresentanteLegal, StringComparer.Ordinal))
                {
                    return Resultado.Exito();
                }

                return TieneAutorizacionAdministrativa(rolesYPermisos)
                    ? Resultado.Exito()
                    : Error.Funcional(
                        "E-SEG-PERMISO-DENEGADO",
                        "No cuenta con autorización vigente para consultar suplencias de cumplimiento.");
            },
            ct);

    private async Task<RespuestaAplicacion<bool>> AutorizarConsultaAsync(
        Func<RolesYPermisosUsuario, Resultado> verificar,
        CancellationToken ct)
    {
        var sesion = ValidarSesionAdministrativa();
        if (sesion.EsFallo)
        {
            return RespuestaAplicacion.Desde<bool>(sesion.Error);
        }

        try
        {
            var rolesYPermisos = await _sesiones.ObtenerRolesYPermisos(_sesion.UsuarioId!.Value, ct).ConfigureAwait(false);
            var autorizacion = verificar(rolesYPermisos);
            return autorizacion.EsFallo
                ? RespuestaAplicacion.Desde<bool>(autorizacion.Error)
                : RespuestaAplicacion.Exito(true);
        }
        catch (DbException ex)
        {
            return RespuestaAplicacion.Desde<bool>(_traductorErrores.Traducir(ex));
        }
    }

    private Resultado ValidarComandoYSesion(Guid comandoId)
    {
        if (comandoId == Guid.Empty)
        {
            return Error.Funcional("E-COM-COMANDO-ID", "El identificador del comando es obligatorio.");
        }

        return ValidarSesionAdministrativa();
    }

    private Resultado ValidarSesionAdministrativa() =>
        !_sesion.Autenticada || _sesion.EsSistema || _sesion.UsuarioId is not { } usuarioId || usuarioId == Guid.Empty
            ? Error.Funcional("E-SEG-SESION", "Debe mantener una sesión humana autenticada y activa para ejecutar esta operación.")
            : Resultado.Exito();

    private async Task<Resultado> VerificarAutorizacionAdministrativa(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        CancellationToken ct)
    {
        var rolesYPermisos = await _sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        return TieneAutorizacionAdministrativa(rolesYPermisos)
            ? Resultado.Exito()
            : Error.Funcional(
                "E-SEG-PERMISO-DENEGADO",
                "No cuenta con autorización vigente para administrar usuarios o roles.");
    }

    private static bool TieneAutorizacionAdministrativa(RolesYPermisosUsuario rolesYPermisos)
    {
        var esAdministrador = rolesYPermisos.Roles.Contains(Rol.NombreAdministradorSistema, StringComparer.Ordinal);
        var tienePermiso = PermisosSistema
            .ExpandirEquivalentes(Rol.PermisoAdministrarUsuariosYRoles)
            .Any(permiso => rolesYPermisos.Permisos.Contains(permiso, StringComparer.Ordinal));
        var esSoloAuditor = !esAdministrador
            && rolesYPermisos.Roles.Contains(Rol.NombreAuditor, StringComparer.Ordinal);
        return esAdministrador || (tienePermiso && !esSoloAuditor);
    }

    private static bool TieneAutorizacionConsultaDirectorioUsuarios(RolesYPermisosUsuario rolesYPermisos) =>
        TieneAutorizacionAdministrativa(rolesYPermisos)
        || rolesYPermisos.Roles.Contains(Rol.NombreAuditor, StringComparer.Ordinal)
        || rolesYPermisos.Permisos.Any(static p =>
            p.StartsWith("d1.", StringComparison.Ordinal)
            || p.StartsWith("d2.", StringComparison.Ordinal)
            || p.StartsWith("d8.", StringComparison.Ordinal)
            || p.StartsWith("d10.", StringComparison.Ordinal)
            || p.StartsWith("d13.", StringComparison.Ordinal)
            || p.StartsWith("d14.", StringComparison.Ordinal)
            || p.StartsWith("caja.", StringComparison.Ordinal)
            || p.StartsWith("contabilidad.", StringComparison.Ordinal)
            || p.StartsWith("reportes.", StringComparison.Ordinal)
            || p.StartsWith("auditoria.", StringComparison.Ordinal)
            || p.StartsWith("seguridad.", StringComparison.Ordinal));

    private static Resultado<UsuarioCreadoDto> ResolverIdempotenciaCrearUsuario(
        ComandoProcesado existente,
        CrearUsuarioComando comando)
    {
        var recuperado = existente.Como<UsuarioCreadoDto>();
        if (!string.Equals(recuperado.NombreUsuario, comando.NombreUsuario.Trim(), StringComparison.Ordinal)
            || recuperado.PersonaId != comando.PersonaId)
        {
            return Error.Funcional(
                "E-COM-IDEMPOTENCIA-CONFLICTO",
                "El identificador del comando ya fue utilizado para crear un usuario distinto.");
        }

        return recuperado;
    }

    private static Resultado<RolCreadoDto> ResolverIdempotenciaCrearRol(
        ComandoProcesado existente,
        CrearRolComando comando)
    {
        var recuperado = existente.Como<RolCreadoDto>();
        var solicitado = CrearRolSolicitado(recuperado.RolId, comando);
        if (solicitado.EsExito)
        {
            var rol = solicitado.Valor;
            if (string.Equals(recuperado.Nombre, rol.Nombre, StringComparison.Ordinal)
                && recuperado.Permisos.ToHashSet().SetEquals(rol.Permisos.Select(MapearPermisoRolDto))
                && recuperado.RolesIncompatiblesId.ToHashSet().SetEquals(rol.RolesIncompatibles))
            {
                return recuperado;
            }
        }

        return Error.Funcional(
            "E-COM-IDEMPOTENCIA-CONFLICTO",
            "El identificador del comando ya fue utilizado para crear un rol con datos distintos.");
    }

    private static Resultado<Rol> CrearRolSolicitado(Guid rolId, CrearRolComando comando) =>
        Rol.Crear(
            rolId,
            comando.Nombre,
            comando.Permisos.Select(p => new PermisoRol(p.Permiso, Dinero.DeCentavos(p.MontoLimiteCentavos))),
            comando.RolesIncompatiblesId);

    private static PermisoRolDto MapearPermisoRolDto(PermisoRol permiso) =>
        new(permiso.Permiso, permiso.MontoLimite.Centavos);

    private static Resultado<SuplenciaRegistradaDto> ResolverIdempotenciaRegistrarSuplencia(
        ComandoProcesado existente,
        RegistrarSuplenciaComando comando)
    {
        var recuperado = existente.Como<SuplenciaRegistradaDto>();
        if (recuperado.UsuarioSuplenteId != comando.UsuarioSuplenteId
            || recuperado.Desde != comando.Desde
            || recuperado.Hasta != comando.Hasta)
        {
            return Error.Funcional(
                "E-COM-IDEMPOTENCIA-CONFLICTO",
                "El identificador del comando ya fue utilizado para otra suplencia.");
        }

        return recuperado;
    }

    private static AsignacionRolDto MapearAsignacionDto(Guid usuarioId, AsignacionRolUsuario asignacion) =>
        new(usuarioId, asignacion.RolId, asignacion.Desde, asignacion.Hasta, asignacion.AsignadoPor);
}
