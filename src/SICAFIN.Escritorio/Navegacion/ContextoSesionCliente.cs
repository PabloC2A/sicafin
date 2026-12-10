using SICAFIN.Escritorio.Pantallas;

namespace SICAFIN.Escritorio.Navegacion;

/// <summary>
/// Instantánea inmutable de los roles y permisos de la sesión autenticada utilizada para evaluar
/// visibilidad y capacidades de cada pantalla sin acoplar la carcasa a cada módulo concreto.
/// </summary>
public sealed class ContextoSesionCliente
{
    /// <summary>Inicializa el contexto de autorización a partir del resultado del inicio de sesión.</summary>
    public ContextoSesionCliente(ResultadoInicioSesionCliente sesion)
    {
        ArgumentNullException.ThrowIfNull(sesion);
        UsuarioId = sesion.UsuarioId;
        NombreUsuario = sesion.NombreUsuario;
        Roles = new HashSet<string>(sesion.Roles, StringComparer.Ordinal);
        Permisos = new HashSet<string>(sesion.Permisos, StringComparer.Ordinal);

        EsAdministrador = Roles.Contains("ADMINISTRADOR_SISTEMA");
        EsAuditor = Roles.Contains("AUDITOR");
        EsRepresentante = Roles.Contains("REPRESENTANTE_LEGAL");
        EsSecretario = Roles.Contains("SECRETARIO");
        EsCajero = Roles.Contains("CAJERO");
        EsSupervisor = Roles.Contains("SUPERVISOR");
        EsOficialCredito = Roles.Contains("OFICIAL_CREDITO");
        EsContador = Roles.Contains("CONTADOR");
        EsOficialCumplimiento = Roles.Contains("OFICIAL_CUMPLIMIENTO");
        EsAuditorExclusivo = EsAuditor && Roles.Count == 1;
    }

    /// <summary>Identificador del usuario autenticado.</summary>
    public Guid UsuarioId { get; }

    /// <summary>Nombre visible del usuario autenticado.</summary>
    public string NombreUsuario { get; }

    /// <summary>Conjunto de códigos de rol asignados al usuario.</summary>
    public IReadOnlySet<string> Roles { get; }

    /// <summary>Conjunto de códigos de permiso efectivos del usuario.</summary>
    public IReadOnlySet<string> Permisos { get; }

    /// <summary>Indica si el usuario posee el rol de administrador del sistema.</summary>
    public bool EsAdministrador { get; }

    /// <summary>Indica si el usuario posee el rol de auditor interno.</summary>
    public bool EsAuditor { get; }

    /// <summary>Indica si el usuario posee el rol de representante legal.</summary>
    public bool EsRepresentante { get; }

    /// <summary>Indica si el usuario posee el rol de secretario.</summary>
    public bool EsSecretario { get; }

    /// <summary>Indica si el usuario posee el rol de cajero.</summary>
    public bool EsCajero { get; }

    /// <summary>Indica si el usuario posee el rol de supervisor de caja.</summary>
    public bool EsSupervisor { get; }

    /// <summary>Indica si el usuario posee el rol de oficial de crédito.</summary>
    public bool EsOficialCredito { get; }

    /// <summary>Indica si el usuario posee el rol de contador.</summary>
    public bool EsContador { get; }

    /// <summary>Indica si el usuario posee el rol de oficial de cumplimiento.</summary>
    public bool EsOficialCumplimiento { get; }

    /// <summary>Indica si la sesión corresponde exclusivamente al rol de auditor interno.</summary>
    public bool EsAuditorExclusivo { get; }

    /// <summary>Verifica si el usuario cuenta con un permiso específico.</summary>
    public bool TienePermiso(string permiso) => Permisos.Contains(permiso);

    /// <summary>Verifica si el usuario cuenta con al menos uno de los permisos declarados por la pantalla.</summary>
    public bool TieneAlgunPermiso(IReadOnlyList<string> permisos) => permisos.Any(Permisos.Contains);

    /// <summary>Verifica si el usuario posee un rol específico.</summary>
    public bool TieneRol(string rol) => Roles.Contains(rol);

    /// <summary>Evalúa si un operador no auditor con el rol requerido posee el permiso indicado.</summary>
    public bool PuedeOperar(bool tieneRol, string permiso) => !EsAuditor && tieneRol && Permisos.Contains(permiso);

    /// <summary>Evalúa si un operador no auditor con el rol requerido posee alguno de los permisos de la pantalla.</summary>
    public bool PuedeOperarPantalla(bool tieneRol, IPantalla pantalla) =>
        !EsAuditor && tieneRol && TieneAlgunPermiso(pantalla.Permisos);

    /// <summary>Evalúa acceso operativo para el rol indicado o consulta en modo lectura para auditor.</summary>
    public bool PuedeOperarOAuditarPantalla(bool tieneRol, IPantalla pantalla) =>
        ((!EsAuditor && tieneRol) || EsAuditor) && TieneAlgunPermiso(pantalla.Permisos);
}
