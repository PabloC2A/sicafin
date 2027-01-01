using SICAFIN.Escritorio.Pantallas;

namespace SICAFIN.Escritorio.Navegacion;

/// <summary>
/// Instantánea inmutable de las capacidades efectivas de la sesión autenticada emitida por el servidor
/// para evaluar visibilidad y habilitación operativa de cada pantalla sin reglas de rol en la interfaz.
/// </summary>
public sealed class ContextoSesionCliente
{
    private const string SufijoLectura = ":lectura";

    /// <summary>Inicializa el contexto de autorización a partir del resultado del inicio de sesión.</summary>
    public ContextoSesionCliente(ResultadoInicioSesionCliente sesion)
    {
        ArgumentNullException.ThrowIfNull(sesion);
        UsuarioId = sesion.UsuarioId;
        NombreUsuario = sesion.NombreUsuario;
        Roles = Array.AsReadOnly(sesion.Roles.ToArray());
        Capacidades = new HashSet<string>(sesion.Capacidades ?? sesion.Permisos, StringComparer.Ordinal);
    }

    /// <summary>Identificador del usuario autenticado.</summary>
    public Guid UsuarioId { get; }

    /// <summary>Nombre visible del usuario autenticado.</summary>
    public string NombreUsuario { get; }

    /// <summary>Roles principales entregados por el servidor, solo para presentación contextual.</summary>
    public IReadOnlyList<string> Roles { get; }

    /// <summary>Conjunto de capacidades efectivas otorgadas por el servidor para la sesión vigente.</summary>
    public IReadOnlySet<string> Capacidades { get; }

    /// <summary>Construye la capacidad de solo lectura asociada a un permiso funcional.</summary>
    public static string CapacidadLectura(string permiso) => $"{permiso}{SufijoLectura}";

    /// <summary>Verifica si la sesión cuenta con una capacidad específica.</summary>
    public bool TieneCapacidad(string capacidad) => Capacidades.Contains(capacidad);

    /// <summary>Verifica si la sesión cuenta con al menos una de las capacidades indicadas.</summary>
    public bool TieneAlgunaCapacidad(IEnumerable<string> capacidades) => capacidades.Any(Capacidades.Contains);

    /// <summary>Verifica si la sesión cuenta con capacidad de solo lectura para un permiso específico.</summary>
    public bool TieneCapacidadLectura(string permiso) => Capacidades.Contains(CapacidadLectura(permiso));

    /// <summary>Verifica si la sesión cuenta con capacidad de solo lectura para alguno de los permisos indicados.</summary>
    public bool TieneAlgunaCapacidadLectura(IEnumerable<string> permisos) =>
        permisos.Any(TieneCapacidadLectura);

    /// <summary>Verifica si la sesión puede operar o consultar en solo lectura alguno de los permisos declarados.</summary>
    public bool TieneAccesoOperativoOLectura(IEnumerable<string> permisos) =>
        TieneAlgunaCapacidad(permisos) || TieneAlgunaCapacidadLectura(permisos);

    /// <summary>Indica si la sesión solo cuenta con acceso de lectura para los permisos de una pantalla.</summary>
    public bool EsSoloLecturaPara(IEnumerable<string> permisos) =>
        !TieneAlgunaCapacidad(permisos) && TieneAlgunaCapacidadLectura(permisos);
}
