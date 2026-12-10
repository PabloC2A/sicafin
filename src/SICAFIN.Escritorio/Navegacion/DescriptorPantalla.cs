using Material.Icons;

namespace SICAFIN.Escritorio.Navegacion;

/// <summary>Menú principal de la barra superior al que pertenece una pantalla.</summary>
public enum ModuloMenuSuperior
{
    /// <summary>Pantalla que no pertenece a un menú desplegable superior (acceso o personalizada).</summary>
    Ninguno = 0,

    /// <summary>Menú de operación institucional (socios, ahorros, caja, créditos, gobierno, cumplimiento, auditoría).</summary>
    Institucion = 1,

    /// <summary>Menú de contabilidad, tesorería y riesgo de cartera.</summary>
    Contabilidad = 2,

    /// <summary>Menú de reportes financieros y estructuras reglamentarias.</summary>
    Reportes = 3,

    /// <summary>Menú de administración del sistema, seguridad, organización y productos.</summary>
    Administracion = 4,
}

/// <summary>Subgrupo dentro del menú Administración.</summary>
public enum GrupoAdministracion
{
    /// <summary>No pertenece al menú Administración.</summary>
    Ninguno = 0,

    /// <summary>Usuarios, roles y suplencias.</summary>
    Seguridad = 1,

    /// <summary>Institución, cajas y división territorial.</summary>
    Organizacion = 2,

    /// <summary>Catálogos, tipos de transacción, parámetros, prevención y operación técnica.</summary>
    Sistema = 3,

    /// <summary>Productos de ahorro y crédito, canales de pago y manual de crédito.</summary>
    Productos = 4,
}

/// <summary>
/// Metadatos declarativos de una pantalla del escritorio: ubicación en menús, sección, orden, icono,
/// acceso rápido opcional y regla de autorización de acceso.
/// </summary>
public sealed record DescriptorPantalla(
    Type TipoPantalla,
    ModuloMenuSuperior ModuloMenu,
    GrupoAdministracion GrupoAdmin,
    string Seccion,
    int OrdenMenu,
    MaterialIconKind Icono,
    Func<ContextoSesionCliente, IPantalla, bool> PuedeAcceder,
    int? OrdenAccesoRapido = null,
    string? TituloAccesoRapido = null);
