using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.SeguridadAuditoriaYDatosPersonales;

/// <summary>Asignación de rol con vigencia y trazabilidad de actor (<c>aud_usuario_rol</c>, SCRUM-32).</summary>
public sealed record AsignacionRolUsuario(
    Guid RolId,
    DateOnly Desde,
    DateOnly? Hasta,
    Guid AsignadoPor);

/// <summary>Estados válidos del ciclo de vida del usuario en el sistema (ES-10).</summary>
public enum EstadoUsuario
{
    /// <summary>Usuario habilitado para operar según sus roles vigentes.</summary>
    Activo,

    /// <summary>Usuario bloqueado por intentos fallidos o disposición administrativa.</summary>
    Bloqueado,

    /// <summary>Usuario dado de baja definitiva.</summary>
    Baja,
}

/// <summary>
/// Usuario interno del sistema sujeto a ES-10, bloqueo por intentos fallidos y segregación de
/// cuentas técnicas no humanas (SCRUM-31 / CU-D13.1).
/// </summary>
public sealed class Usuario
{
    /// <summary>Identificador reservado de la cuenta técnica interna <c>sistema</c>.</summary>
    public static readonly Guid UsuarioSistemaId = Guid.Parse("4d6b86d3-7e0b-59ce-9ce1-618fb72a49b1");

    /// <summary>Permiso granular de CU-D13.9 Desbloquear o dar de baja a un usuario (SCRUM-142).</summary>
    public const string PermisoDesbloquearODarDeBaja = "d13.desbloquear_o_dar_de_baja_a_un_usuario";

    /// <summary>Permisos habilitados para desbloquear un usuario bloqueado (CA-4, RNF-08, SCRUM-142).</summary>
    private static readonly HashSet<string> PermisosDesbloqueo = new(StringComparer.Ordinal)
    {
        "d13.desbloquear_usuario",
        "d13.administrar_usuarios",
        "d13.administrar_usuarios_y_roles",
        PermisoDesbloquearODarDeBaja,
    };

    private readonly List<AsignacionRolUsuario> _asignacionesRol = [];

    /// <summary>Inicializa la entidad usuario con su estado persistido y naturaleza de persona.</summary>
    public Usuario(
        Guid usuarioId,
        Guid personaId,
        string nombreUsuario,
        string hashClave,
        bool segundoFactorActivo,
        EstadoUsuario estado,
        DateOnly fechaAlta,
        DateOnly? fechaBaja,
        bool esPersonaNatural)
    {
        if (usuarioId == Guid.Empty)
        {
            throw new ArgumentException("El identificador de usuario no puede ser vacío.", nameof(usuarioId));
        }

        if (personaId == Guid.Empty)
        {
            throw new ArgumentException("El identificador de persona no puede ser vacío.", nameof(personaId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(nombreUsuario);
        ArgumentException.ThrowIfNullOrWhiteSpace(hashClave);

        UsuarioId = usuarioId;
        PersonaId = personaId;
        NombreUsuario = nombreUsuario.Trim();
        HashClave = hashClave;
        SegundoFactorActivo = segundoFactorActivo;
        Estado = estado;
        FechaAlta = fechaAlta;
        FechaBaja = fechaBaja;
        EsPersonaNatural = esPersonaNatural;
    }

    /// <summary>Identificador único del usuario (<c>aud_usuario.usuario_id</c>).</summary>
    public Guid UsuarioId { get; }

    /// <summary>Identificador de la persona asociada (<c>aud_usuario.persona_id</c>).</summary>
    public Guid PersonaId { get; }

    /// <summary>Nombre único de acceso sin distinguir cuentas técnicas internas.</summary>
    public string NombreUsuario { get; }

    /// <summary>Resumen criptográfico PHC <c>$argon2id$...</c> almacenado en base de datos.</summary>
    public string HashClave { get; }

    /// <summary>Indica si el segundo factor de autenticación se encuentra habilitado.</summary>
    public bool SegundoFactorActivo { get; }

    /// <summary>Estado vigente del usuario (ES-10).</summary>
    public EstadoUsuario Estado { get; private set; }

    /// <summary>Fecha de alta institucional del usuario.</summary>
    public DateOnly FechaAlta { get; }

    /// <summary>Fecha de baja si el usuario fue retirado del servicio activo.</summary>
    public DateOnly? FechaBaja { get; private set; }

    /// <summary>Indica si corresponde a una persona natural habilitada para acceso interactivo.</summary>
    public bool EsPersonaNatural { get; }

    /// <summary>Asignaciones de rol vigentes o históricas cargadas para este usuario.</summary>
    public IReadOnlyList<AsignacionRolUsuario> AsignacionesRol => _asignacionesRol.AsReadOnly();

    /// <summary>Determina si corresponde a una cuenta técnica no humana (<c>sistema</c> o persona jurídica).</summary>
    public bool EsCuentaTecnica =>
        UsuarioId == UsuarioSistemaId
        || string.Equals(NombreUsuario, "sistema", StringComparison.OrdinalIgnoreCase)
        || !EsPersonaNatural;

    /// <summary>Convierte el literal persistido en SQLite hacia <see cref="EstadoUsuario"/>.</summary>
    public static EstadoUsuario ParsearEstado(string estadoTexto) => estadoTexto switch
    {
        "ACTIVO" => EstadoUsuario.Activo,
        "BLOQUEADO" => EstadoUsuario.Bloqueado,
        "BAJA" => EstadoUsuario.Baja,
        _ => throw new ArgumentOutOfRangeException(nameof(estadoTexto), estadoTexto, "Estado de usuario desconocido."),
    };

    /// <summary>Devuelve el literal canónico persistido en <c>aud_usuario.estado</c>.</summary>
    public string EstadoComoTexto() => Estado switch
    {
        EstadoUsuario.Activo => "ACTIVO",
        EstadoUsuario.Bloqueado => "BLOQUEADO",
        EstadoUsuario.Baja => "BAJA",
        _ => throw new InvalidOperationException("Estado de usuario no soportado."),
    };

    /// <summary>
    /// Evalúa las reglas de acceso interactivo y la validez de la credencial (operación
    /// <c>Usuario.iniciarSesion</c> del diagrama de clases).
    /// </summary>
    public Resultado IniciarSesion(bool claveValida)
    {
        if (EsCuentaTecnica)
        {
            return Error.Funcional(
                "E-SEG-CUENTA-TECNICA",
                "Las cuentas técnicas o jurídicas no pueden iniciar sesión interactiva.");
        }

        if (Estado == EstadoUsuario.Baja || FechaBaja is not null)
        {
            return Error.Funcional(
                "E-SEG-USUARIO-INACTIVO",
                "El usuario no se encuentra activo para operar en el sistema.");
        }

        if (Estado == EstadoUsuario.Bloqueado)
        {
            return Error.Funcional(
                "E-SEG-USUARIO-BLOQUEADO",
                "El usuario se encuentra bloqueado; solicite el desbloqueo a un administrador autorizado.");
        }

        if (!claveValida)
        {
            return Error.Funcional(
                "E-SEG-CREDENCIALES",
                "El usuario o la contraseña ingresados no son válidos.");
        }

        return Resultado.Exito();
    }

    /// <summary>
    /// Transiciona el usuario a estado bloqueado al alcanzar el umbral institucional de fallos
    /// (operación <c>Usuario.bloquear</c>, ES-10).
    /// </summary>
    public Resultado Bloquear()
    {
        if (EsCuentaTecnica)
        {
            return Error.Funcional(
                "E-SEG-CUENTA-TECNICA",
                "La cuenta técnica del sistema no admite bloqueo interactivo.");
        }

        if (Estado == EstadoUsuario.Baja || FechaBaja is not null)
        {
            return Error.Funcional(
                "E-SEG-ESTADO-INVALIDO",
                "No se puede bloquear un usuario que ya fue dado de baja.");
        }

        if (Estado == EstadoUsuario.Bloqueado)
        {
            return Error.Funcional(
                "E-SEG-ESTADO-INVALIDO",
                "El usuario ya se encuentra bloqueado.");
        }

        Estado = EstadoUsuario.Bloqueado;
        return Resultado.Exito();
    }

    /// <summary>
    /// Restablece un usuario bloqueado a <see cref="EstadoUsuario.Activo"/> únicamente cuando el
    /// actor posee permiso administrativo explícito (CA-4, RNF-08).
    /// </summary>
    public Resultado Desbloquear(IReadOnlyCollection<string> permisosActor)
    {
        ArgumentNullException.ThrowIfNull(permisosActor);

        var autorizado = permisosActor.Any(p => PermisosDesbloqueo.Contains(p));
        if (!autorizado)
        {
            return Error.Funcional(
                "E-SEG-PERMISO-DENEGADO",
                "Solo un administrador con permiso autorizado puede desbloquear un usuario.");
        }

        if (EsCuentaTecnica)
        {
            return Error.Funcional(
                "E-SEG-CUENTA-TECNICA",
                "La cuenta técnica del sistema no admite desbloqueo administrativo.");
        }

        if (Estado != EstadoUsuario.Bloqueado || FechaBaja is not null)
        {
            return Error.Funcional(
                "E-SEG-ESTADO-INVALIDO",
                "Solo se puede desbloquear un usuario activo en estado bloqueado.");
        }

        Estado = EstadoUsuario.Activo;
        return Resultado.Exito();
    }

    /// <summary>
    /// Da de baja definitiva al usuario desde <see cref="EstadoUsuario.Activo"/> o
    /// <see cref="EstadoUsuario.Bloqueado"/> (ES-10, CU-D13.9, SCRUM-142), impidiendo dejar
    /// al sistema sin administrador activo y cerrando sus asignaciones de rol sin borrar historial.
    /// </summary>
    public Resultado<IReadOnlyList<AsignacionRolUsuario>> DarDeBaja(
        DateOnly fechaBaja,
        DateOnly fechaOperativa,
        bool esUnicoAdministradorActivo)
    {
        if (EsCuentaTecnica)
        {
            return Error.Funcional(
                "E-SEG-CUENTA-TECNICA",
                "La cuenta técnica del sistema no admite baja administrativa.");
        }

        if (Estado == EstadoUsuario.Baja || FechaBaja is not null)
        {
            return Error.Funcional(
                "E-SEG-ESTADO-INVALIDO",
                "El usuario ya se encuentra dado de baja.");
        }

        if (fechaOperativa == default)
        {
            return Error.Funcional(
                CodigosError.Reg013,
                "No existe una fecha operativa abierta para ejecutar la baja del usuario.");
        }

        if (fechaBaja == default || fechaBaja < FechaAlta || fechaBaja != fechaOperativa)
        {
            return Error.Funcional(
                "E-SEG-FECHA-BAJA-INVALIDA",
                "La fecha de baja debe coincidir con la fecha operativa vigente y no puede ser anterior a la fecha de alta del usuario.");
        }

        if (esUnicoAdministradorActivo)
        {
            return Error.Funcional(
                "E-SEG-ULTIMO-ADMINISTRADOR",
                "No se puede dar de baja al único administrador del sistema activo.");
        }

        Estado = EstadoUsuario.Baja;
        FechaBaja = fechaBaja;

        var fechaCierre = fechaBaja.AddDays(-1);
        var cerradas = new List<AsignacionRolUsuario>();
        for (var i = 0; i < _asignacionesRol.Count; i++)
        {
            var actual = _asignacionesRol[i];
            // Desde se conserva intacto por historial y disparadores SQLite (trg_aud_usuario_rol__incompatible_update,
            // CHECK (hasta >= desde)); la vigencia efectiva queda cerrada por aud_usuario.estado = 'ACTIVO' AND aud_usuario.fecha_baja IS NULL.
            var nuevoHasta = actual.Desde < fechaBaja ? fechaCierre : actual.Desde;
            if (actual.Hasta is null || actual.Hasta.Value > nuevoHasta)
            {
                var cerrada = actual with { Hasta = nuevoHasta };
                _asignacionesRol[i] = cerrada;
                cerradas.Add(cerrada);
            }
        }

        return Resultado<IReadOnlyList<AsignacionRolUsuario>>.Exito(cerradas);
    }

    /// <summary>
    /// Crea un usuario humano o de servicio en estado <see cref="EstadoUsuario.Activo"/> validando
    /// que no invada la cuenta técnica <c>sistema</c> y posea resumen Argon2id PHC válido (SCRUM-32 CA-1).
    /// </summary>
    public static Resultado<Usuario> Crear(
        Guid usuarioId,
        Guid personaId,
        string nombreUsuario,
        string hashClave,
        DateOnly fechaAlta,
        bool esPersonaNatural = true,
        bool segundoFactorActivo = false)
    {
        if (usuarioId == Guid.Empty || personaId == Guid.Empty)
        {
            return Error.Funcional(
                "E-AUD-010",
                "Los identificadores de usuario y persona son obligatorios.");
        }

        if (string.IsNullOrWhiteSpace(nombreUsuario) || nombreUsuario.Trim().Length > 50)
        {
            return Error.Funcional(
                "E-AUD-010",
                "El nombre de usuario es obligatorio y no puede superar 50 caracteres.");
        }

        var nombreLimpio = nombreUsuario.Trim();
        if (usuarioId == UsuarioSistemaId || string.Equals(nombreLimpio, "sistema", StringComparison.OrdinalIgnoreCase))
        {
            return Error.Funcional(
                "E-SEG-CUENTA-TECNICA",
                "La cuenta técnica sistema es única y reservada por el núcleo.");
        }

        if (string.IsNullOrWhiteSpace(hashClave)
            || hashClave.Length > 255
            || !hashClave.StartsWith("$argon2id$v=19$", StringComparison.Ordinal))
        {
            return Error.Funcional(
                "E-SEG-CREDENCIALES",
                "La clave inicial debe almacenarse derivada en formato Argon2id PHC válido.");
        }

        return new Usuario(
            usuarioId,
            personaId,
            nombreLimpio,
            hashClave,
            segundoFactorActivo,
            EstadoUsuario.Activo,
            fechaAlta,
            fechaBaja: null,
            esPersonaNatural);
    }

    /// <summary>Reemplaza en memoria las asignaciones cargadas desde <c>aud_usuario_rol</c>.</summary>
    public void CargarAsignaciones(IEnumerable<AsignacionRolUsuario> asignaciones)
    {
        ArgumentNullException.ThrowIfNull(asignaciones);
        _asignacionesRol.Clear();
        _asignacionesRol.AddRange(asignaciones);
    }

    /// <summary>
    /// Asigna un rol al usuario validando segregación de funciones (<c>aud_incompatibilidad_rol</c>),
    /// no solapamiento y excepción temporal acotada por suplencia OC vigente
    /// (operación <c>Usuario.asignarRol</c>; CA-1, CA-4, CA-8).
    /// </summary>
    public Resultado<AsignacionRolUsuario> AsignarRol(
        Guid rolId,
        DateOnly desde,
        DateOnly? hasta,
        Guid asignadoPor,
        IReadOnlySet<Guid> rolesIncompatibles,
        IReadOnlyCollection<SuplenciaRol>? suplenciasVigentes = null)
    {
        if (EsCuentaTecnica)
        {
            return Error.Funcional(
                "E-SEG-CUENTA-TECNICA",
                "No se permite modificar roles sobre la cuenta técnica sistema ni sobre personas jurídicas.");
        }

        if (Estado == EstadoUsuario.Baja || FechaBaja is not null)
        {
            return Error.Funcional(
                "E-SEG-USUARIO-INACTIVO",
                "No se pueden asignar roles a un usuario dado de baja.");
        }

        if (rolId == Guid.Empty || asignadoPor == Guid.Empty)
        {
            return Error.Funcional(
                "E-AUD-014",
                "El rol y el usuario que realiza la asignación son obligatorios.");
        }

        if (hasta is not null && hasta.Value < desde)
        {
            return Error.Funcional(
                "E-AUD-014",
                "La fecha de fin de la asignación de rol no puede ser anterior a la fecha de inicio.");
        }

        ArgumentNullException.ThrowIfNull(rolesIncompatibles);

        var limiteNuevo = hasta ?? DateOnly.MaxValue;
        foreach (var existente in _asignacionesRol)
        {
            if (existente.RolId == rolId)
            {
                continue;
            }

            var limiteExistente = existente.Hasta ?? DateOnly.MaxValue;
            var periodosSolapados = existente.Desde <= limiteNuevo && desde <= limiteExistente;
            if (!periodosSolapados || !rolesIncompatibles.Contains(existente.RolId))
            {
                continue;
            }

            var autorizadoPorSuplencia = existente.RolId == Rol.RepresentanteLegalId
                && rolId == Rol.OficialCumplimientoId
                && suplenciasVigentes is not null
                && suplenciasVigentes.Any(s => s.PermiteAsignacionTemporal(
                    UsuarioId,
                    Rol.RepresentanteLegalId,
                    Rol.OficialCumplimientoId,
                    desde,
                    hasta));

            if (!autorizadoPorSuplencia)
            {
                return Error.Funcional(
                    "E-AUD-012",
                    "El usuario ya posee un rol incompatible vigente en el mismo período.");
            }
        }

        var indicePrevio = _asignacionesRol.FindIndex(a => a.RolId == rolId);
        if (indicePrevio >= 0)
        {
            var previa = _asignacionesRol[indicePrevio];
            var limitePrevio = previa.Hasta ?? DateOnly.MaxValue;
            if (previa.Desde <= limiteNuevo && desde <= limitePrevio)
            {
                return Error.Funcional(
                    "E-DAT-006",
                    "El rol ya se encuentra asignado al usuario en un período solapado.");
            }

            var reemplazo = new AsignacionRolUsuario(rolId, desde, hasta, asignadoPor);
            _asignacionesRol[indicePrevio] = reemplazo;
            return reemplazo;
        }

        var nueva = new AsignacionRolUsuario(rolId, desde, hasta, asignadoPor);
        _asignacionesRol.Add(nueva);
        return nueva;
    }

    /// <summary>
    /// Cierra la vigencia de un rol asignado registrando su fecha de retiro e impidiendo
    /// re-extender roles cerrados por suplencia (operación <c>Usuario.retirarRol</c>; CA-2, CA-9).
    /// </summary>
    public Resultado<AsignacionRolUsuario> RetirarRol(
        Guid rolId,
        DateOnly fechaRetiro,
        IReadOnlyCollection<SuplenciaRol>? suplenciasRelacionadas = null)
    {
        if (EsCuentaTecnica)
        {
            return Error.Funcional(
                "E-SEG-CUENTA-TECNICA",
                "No se permite retirar roles de la cuenta técnica del sistema.");
        }

        if (rolId == Guid.Empty)
        {
            return Error.Funcional("E-AUD-011", "El identificador del rol a retirar es obligatorio.");
        }

        var indice = _asignacionesRol.FindIndex(a => a.RolId == rolId);
        if (indice < 0)
        {
            return Error.Funcional("E-AUD-011", "El usuario no tiene asignado el rol indicado.");
        }

        var actual = _asignacionesRol[indice];
        if (fechaRetiro < actual.Desde)
        {
            return Error.Funcional(
                "E-AUD-014",
                "La fecha de retiro del rol no puede ser anterior a su fecha de inicio.");
        }

        if (rolId == Rol.OficialCumplimientoId && suplenciasRelacionadas is not null)
        {
            var autorizadaVigente = suplenciasRelacionadas.Any(s =>
                s.PermiteAsignacionTemporal(
                    UsuarioId,
                    Rol.RepresentanteLegalId,
                    Rol.OficialCumplimientoId,
                    actual.Desde,
                    fechaRetiro));

            if (!autorizadaVigente)
            {
                var suplenciaCerradaExcedida = suplenciasRelacionadas.Any(s =>
                    s.Estado != EstadoSuplenciaRol.Vigente
                    && s.UsuarioSuplenteId == UsuarioId
                    && s.RolSuplidoId == Rol.OficialCumplimientoId
                    && s.FechaCierre is not null
                    && s.Desde <= actual.Desde
                    && actual.Desde <= s.Hasta
                    && (fechaRetiro > s.FechaCierre.Value || (actual.Hasta is not null && fechaRetiro > actual.Hasta.Value)));

                if (suplenciaCerradaExcedida)
                {
                    return Error.Funcional(
                        "E-AUD-013",
                        "No se puede re-extender un rol temporal cuya suplencia ya fue finalizada o revocada.");
                }
            }
        }

        var actualizada = actual with { Hasta = fechaRetiro };
        _asignacionesRol[indice] = actualizada;
        return actualizada;
    }

    /// <summary>
    /// Cierra o invalida una asignación de rol vinculada a una suplencia finalizada o revocada:
    /// acorta <c>Hasta</c> cuando ya inició y colapsa al <c>FechaCierre</c> cuando tenía inicio futuro
    /// (SCRUM-32 CA-9, Issue #20).
    /// </summary>
    public Resultado<AsignacionRolUsuario> CerrarRolPorSuplencia(Guid rolId, SuplenciaRol suplenciaCerrada)
    {
        if (EsCuentaTecnica)
        {
            return Error.Funcional(
                "E-SEG-CUENTA-TECNICA",
                "No se permite modificar roles de la cuenta técnica del sistema.");
        }

        if (rolId == Guid.Empty)
        {
            return Error.Funcional("E-AUD-011", "El identificador del rol a cerrar es obligatorio.");
        }

        ArgumentNullException.ThrowIfNull(suplenciaCerrada);

        if (suplenciaCerrada.Estado == EstadoSuplenciaRol.Vigente || suplenciaCerrada.FechaCierre is not { } fechaCierre)
        {
            return Error.Funcional(
                "E-AUD-016",
                "La suplencia debe estar cerrada con fecha de cierre para invalidar el rol asociado.");
        }

        var indice = _asignacionesRol.FindIndex(a =>
            a.RolId == rolId
            && a.Desde >= suplenciaCerrada.Desde
            && a.Desde <= suplenciaCerrada.Hasta);
        if (indice < 0)
        {
            return Error.Funcional("E-AUD-011", "El usuario no tiene una asignación vinculada a esa suplencia.");
        }

        var actual = _asignacionesRol[indice];
        var actualizada = actual.Desde > fechaCierre
            ? actual with { Desde = fechaCierre, Hasta = fechaCierre }
            : (actual.Hasta is null || actual.Hasta.Value > fechaCierre
                ? actual with { Hasta = fechaCierre }
                : actual);

        _asignacionesRol[indice] = actualizada;
        return actualizada;
    }
}
