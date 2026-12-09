using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.SeguridadAuditoriaYDatosPersonales;

/// <summary>
/// Permiso asignado a un rol institucional con su tope monetario autorizado
/// (<c>aud_rol_permiso</c>; SCRUM-32).
/// </summary>
public sealed record PermisoRol(string Permiso, Dinero MontoLimite);

/// <summary>
/// Rol del sistema de control de acceso basado en roles con permisos, montos límite e
/// incompatibilidades de segregación de funciones (<c>aud_rol</c>; SCRUM-32, DEC-89).
/// </summary>
public sealed class Rol
{
    /// <summary>Límite físico superior permitido por la restricción de <c>aud_rol_permiso.monto_limite</c>.</summary>
    public const long MontoLimiteMaximoCentavos = Dinero.MaximoCentavos;

    /// <summary>Permiso requerido para ejecutar operaciones de administración de usuarios y roles.</summary>
    public const string PermisoAdministrarUsuariosYRoles = "d13.administrar_usuarios_y_roles";

    /// <summary>Nombre canónico del rol administrador del sistema.</summary>
    public const string NombreAdministradorSistema = "ADMINISTRADOR_SISTEMA";

    /// <summary>Nombre canónico del rol Oficial de Cumplimiento.</summary>
    public const string NombreOficialCumplimiento = "OFICIAL_CUMPLIMIENTO";

    /// <summary>Nombre canónico del rol Representante Legal.</summary>
    public const string NombreRepresentanteLegal = "REPRESENTANTE_LEGAL";

    /// <summary>Nombre canónico del rol Auditor.</summary>
    public const string NombreAuditor = "AUDITOR";

    /// <summary>Identificador sembrado para <c>ADMINISTRADOR_SISTEMA</c>.</summary>
    public static readonly Guid AdministradorSistemaId = Guid.Parse("a07564e0-6d4c-5561-9aa2-8530b9132c29");

    /// <summary>Identificador sembrado para <c>OFICIAL_CUMPLIMIENTO</c>.</summary>
    public static readonly Guid OficialCumplimientoId = Guid.Parse("3907235b-8e5f-5c1a-9303-cf24aa7c4dbd");

    /// <summary>Identificador sembrado para <c>REPRESENTANTE_LEGAL</c>.</summary>
    public static readonly Guid RepresentanteLegalId = Guid.Parse("4c87f77b-deed-55a2-ac01-f70f80e03581");

    /// <summary>Identificador sembrado para <c>AUDITOR</c>.</summary>
    public static readonly Guid AuditorId = Guid.Parse("52eb93ee-18da-5c06-bc11-6359f09e6550");

    private readonly List<PermisoRol> _permisos;
    private readonly List<Guid> _rolesIncompatibles;

    private Rol(
        Guid rolId,
        string nombre,
        List<PermisoRol> permisos,
        List<Guid> rolesIncompatibles)
    {
        RolId = rolId;
        Nombre = nombre;
        _permisos = permisos;
        _rolesIncompatibles = rolesIncompatibles;
    }

    /// <summary>Identificador único del rol (<c>aud_rol.rol_id</c>).</summary>
    public Guid RolId { get; }

    /// <summary>Nombre único del rol institucional.</summary>
    public string Nombre { get; }

    /// <summary>Lista de permisos y topes monetarios asignados al rol.</summary>
    public IReadOnlyList<PermisoRol> Permisos => _permisos.AsReadOnly();

    /// <summary>Identificadores de roles incompatibles para segregación de funciones.</summary>
    public IReadOnlyList<Guid> RolesIncompatibles => _rolesIncompatibles.AsReadOnly();

    /// <summary>
    /// Crea un rol nuevo validando nombre, permisos con tope monetario no negativo e
    /// incompatibilidades sin autorreferencia (SCRUM-32 CA-3).
    /// </summary>
    public static Resultado<Rol> Crear(
        Guid rolId,
        string nombre,
        IEnumerable<PermisoRol> permisos,
        IEnumerable<Guid>? rolesIncompatibles = null)
    {
        if (rolId == Guid.Empty)
        {
            return Error.Funcional("E-AUD-019", "El identificador del rol es obligatorio.");
        }

        if (string.IsNullOrWhiteSpace(nombre) || nombre.Trim().Length > 200)
        {
            return Error.Funcional(
                "E-AUD-019",
                "El nombre del rol es obligatorio y no puede superar 200 caracteres.");
        }

        ArgumentNullException.ThrowIfNull(permisos);

        var permisosNormalizados = new List<PermisoRol>();
        var permisosUnicos = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in permisos)
        {
            if (item is null || string.IsNullOrWhiteSpace(item.Permiso) || item.Permiso.Trim().Length > 200)
            {
                return Error.Funcional(
                    "E-AUD-019",
                    "Cada permiso del rol es obligatorio y no puede superar 200 caracteres.");
            }

            if (item.MontoLimite.Centavos < 0 || item.MontoLimite.Centavos > MontoLimiteMaximoCentavos)
            {
                return Error.Funcional(
                    "E-AUD-019",
                    "El monto límite del permiso no puede ser negativo ni superar el máximo permitido.");
            }

            var codigoLimpio = item.Permiso.Trim();
            if (!permisosUnicos.Add(codigoLimpio))
            {
                return Error.Funcional(
                    "E-AUD-019",
                    "No se permiten permisos duplicados en la definición de un rol.");
            }

            permisosNormalizados.Add(new PermisoRol(codigoLimpio, item.MontoLimite));
        }

        if (permisosNormalizados.Count == 0)
        {
            return Error.Funcional(
                "E-AUD-019",
                "Todo rol creado administrativamente debe declarar al menos un permiso.");
        }

        var incompatiblesNormalizados = new List<Guid>();
        var incompatiblesUnicos = new HashSet<Guid>();
        if (rolesIncompatibles is not null)
        {
            foreach (var incompatibleId in rolesIncompatibles)
            {
                if (incompatibleId == Guid.Empty || incompatibleId == rolId)
                {
                    return Error.Funcional(
                        "E-AUD-019",
                        "La lista de roles incompatibles contiene un identificador inválido o igual al propio rol.");
                }

                if (incompatiblesUnicos.Add(incompatibleId))
                {
                    incompatiblesNormalizados.Add(incompatibleId);
                }
            }
        }

        return new Rol(rolId, nombre.Trim(), permisosNormalizados, incompatiblesNormalizados);
    }

    /// <summary>Reconstituye un rol persistido desde la base de datos.</summary>
    public static Rol Reconstituir(
        Guid rolId,
        string nombre,
        IEnumerable<PermisoRol>? permisos = null,
        IEnumerable<Guid>? rolesIncompatibles = null)
    {
        if (rolId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del rol no puede ser vacío.", nameof(rolId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(nombre);

        return new Rol(
            rolId,
            nombre.Trim(),
            permisos is null ? [] : [.. permisos],
            rolesIncompatibles is null ? [] : [.. rolesIncompatibles]);
    }

    /// <summary>Evalúa si el rol posee el permiso solicitado sin validación monetaria.</summary>
    public bool Puede(string permiso)
    {
        if (string.IsNullOrWhiteSpace(permiso))
        {
            return false;
        }

        var limpio = permiso.Trim();
        return _permisos.Any(p => string.Equals(p.Permiso, limpio, StringComparison.Ordinal));
    }

    /// <summary>
    /// Evalúa si el rol autoriza el permiso indicado para el monto exacto en centavos
    /// (operación <c>Rol.puede</c> del diagrama de clases).
    /// </summary>
    public bool Puede(string permiso, Dinero monto)
    {
        if (string.IsNullOrWhiteSpace(permiso) || monto.Centavos < 0)
        {
            return false;
        }

        var limpio = permiso.Trim();
        var encontrado = _permisos.FirstOrDefault(p => string.Equals(p.Permiso, limpio, StringComparison.Ordinal));
        return encontrado is not null && monto.Centavos <= encontrado.MontoLimite.Centavos;
    }

    /// <summary>Indica si el rol actual declara incompatibilidad directa con <paramref name="otroRolId"/>.</summary>
    public bool EsIncompatibleCon(Guid otroRolId) => _rolesIncompatibles.Contains(otroRolId);
}
