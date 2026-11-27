using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.SeguridadAuditoriaYDatosPersonales;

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

    /// <summary>Permisos habilitados para desbloquear un usuario bloqueado (CA-4, RNF-08).</summary>
    private static readonly HashSet<string> PermisosDesbloqueo = new(StringComparer.Ordinal)
    {
        "d13.desbloquear_usuario",
        "d13.administrar_usuarios",
    };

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
    public DateOnly? FechaBaja { get; }

    /// <summary>Indica si corresponde a una persona natural habilitada para acceso interactivo.</summary>
    public bool EsPersonaNatural { get; }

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
}
