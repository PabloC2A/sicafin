namespace SICAFIN.Domain.Seguridad;

/// <summary>
/// Catálogo de permisos del sistema. Los roles agrupan permisos; los casos
/// de uso los exigirán cuando la UI llame con sesión.
/// </summary>
public static class Permisos
{
    public const string ClientesCrear = "clientes.crear";
    public const string ClientesEditar = "clientes.editar";
    public const string ClientesAprobar = "clientes.aprobar";
    public const string ClientesCerrar = "clientes.cerrar";
    public const string ClientesConsultar = "clientes.consultar";

    public const string AhorrosOperar = "ahorros.operar";
    public const string AhorrosConsultar = "ahorros.consultar";

    /// <summary>Aprobar, rechazar o devolver a pendiente la solicitud de una cuenta de ahorro (quien controla lo pactado).</summary>
    public const string AhorrosAprobar = "ahorros.aprobar";

    /// <summary>Deshacer o ajustar un depósito o retiro registrado por error (en el turno y el día en que se hizo).</summary>
    public const string AhorrosCorregir = "ahorros.corregir";

    /// <summary>Bloquear o desbloquear una cuenta de ahorro y retener o liberar sus fondos (medidas que frenan a la ventanilla).</summary>
    public const string AhorrosBloquear = "ahorros.bloquear";

    public const string CreditosSolicitar = "creditos.solicitar";
    public const string CreditosAprobar = "creditos.aprobar";
    public const string CreditosDesembolsar = "creditos.desembolsar";
    public const string CreditosConsultar = "creditos.consultar";

    public const string ContabilidadRegistrar = "contabilidad.registrar";
    public const string ContabilidadCerrar = "contabilidad.cerrar";
    public const string ContabilidadConsultar = "contabilidad.consultar";

    public const string InicioInstitucional = "inicio.institucional";
    public const string InicioMayoresAhorros = "inicio.mayores-ahorros";
    public const string InicioSupervisionCaja = "inicio.supervision-caja";

    public const string ReportesVer = "reportes.ver";

    public const string AdminUsuarios = "admin.usuarios";
    public const string AdminRoles = "admin.roles";

    public const string CatalogosConsultar = "catalogos.consultar";
    public const string CatalogosGestionar = "catalogos.gestionar";

    public static IReadOnlyList<string> Todos() =>
    [
        ClientesCrear, ClientesEditar, ClientesAprobar, ClientesCerrar, ClientesConsultar,
        AhorrosOperar, AhorrosConsultar, AhorrosAprobar, AhorrosCorregir, AhorrosBloquear,
        CreditosSolicitar, CreditosAprobar, CreditosDesembolsar, CreditosConsultar,
        ContabilidadRegistrar, ContabilidadCerrar, ContabilidadConsultar,
        ReportesVer, InicioInstitucional, InicioMayoresAhorros, InicioSupervisionCaja,
        AdminUsuarios, AdminRoles,
        CatalogosConsultar, CatalogosGestionar
    ];
}
