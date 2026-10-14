using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Desktop.Bootstrap;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Productos;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Tests.Soporte;

/// <summary>
/// Plan contable de PRUEBA. No es el plan de ninguna caja: una instalación limpia no trae cuentas (las configura el
/// contador) y las pruebas que postean asientos necesitan cuentas con las que operar. Esta clase las declara de forma
/// explícita; las pruebas nuevas deben declarar sus propias cuentas, no reutilizar estas.
/// </summary>
public static class PlanContablePrueba
{
    private static readonly (string Codigo, string Nombre, bool Posteable)[] Cuentas =
    [
        ("1", "ACTIVO", false),
        ("1.1", "FONDOS DISPONIBLES", false),
        ("1.1.01", "CAJA", false),
        ("1.1.01.05", "EFECTIVO", false),
        ("1.1.01.05.05", "EFECTIVO OFICINA", true),
        ("1.4", "CARTERA DE CREDITOS", false),
        ("1.4.02", "CARTERA POR VENCER", false),
        ("1.4.02.05", "MICROCREDITO POR VENCER", true),
        ("1.4.04", "CARTERA VENCIDA", false),
        ("1.4.04.05", "MICROCREDITO VENCIDO", true),
        ("2", "PASIVOS", false),
        ("2.1", "OBLIGACIONES CON EL PUBLICO", false),
        ("2.1.01", "DEPOSITOS A LA VISTA", false),
        ("2.1.01.35", "AHORROS", false),
        ("2.1.01.35.05", "DEPOSITO DE AHORRO A LA VISTA", true),
        ("2.1.03", "DEPOSITOS A PLAZO", false),
        ("2.1.03.05", "DE 1 A 30 DIAS", false),
        ("2.1.03.05.05", "DE 1 A 30 DIAS", true),
        ("2.1.03.10", "DE 31 A 60 DIAS", false),
        ("2.1.03.10.05", "DE 31 A 60 DIAS", true),
        ("2.1.03.20", "DE 91 A 180 DIAS", false),
        ("2.1.03.20.05", "DE 91 A 180 DIAS", true),
        ("2.5", "CUENTAS POR PAGAR", false),
        ("2.5.01", "INTERESES POR PAGAR", false),
        ("2.5.01.90", "OTROS", false),
        ("2.5.01.90.10", "INTERESES CAUSADOS POR PAGAR", true),
        ("2.5.05", "IMPUESTOS POR PAGAR", false),
        ("2.5.05.05", "IVA POR PAGAR SRI", true),
        ("2.5.05.10", "RETENCIONES EN LA FUENTE POR PAGAR", true),
        ("2.5.90", "OTRAS", false),
        ("2.5.90.90", "OTRAS", false),
        ("2.5.90.90.10", "SEGURO DE DESGRAVAMEN", true),
        ("2.5.90.90.20", "VALORES A FAVOR DE SOCIOS", true),
        ("2.5.90.90.30", "EXCEDENTES POR PAGAR", true),
        ("2.9", "OTROS PASIVOS", false),
        ("2.9.01", "FONDOS", false),
        ("2.9.01.90", "OTROS FONDOS", false),
        ("2.9.01.90.05", "FONDO MORTUORIO", true),
        ("3", "PATRIMONIO", false),
        ("3.1", "CAPITAL SOCIAL", false),
        ("3.1.03", "APORTES DE SOCIOS", false),
        ("3.1.03.05", "CERTIFICADOS", false),
        ("3.1.03.05.05", "CERTIFICADOS DE APORTACION", true),
        ("3.6", "RESULTADOS", false),
        ("3.6.01", "EXCEDENTES", false),
        ("3.6.01.05", "EXCEDENTES POR DISTRIBUIR", true),
        ("4", "GASTOS", false),
        ("4.1", "INTERESES CAUSADOS", false),
        ("4.1.01", "OBLIGACIONES CON EL PUBLICO", false),
        ("4.1.01.15", "DEPOSITOS", false),
        ("4.1.01.15.05", "DEPOSITOS DE AHORROS A LA VISTA", true),
        ("5", "INGRESOS", false),
        ("5.1", "INTERESES GANADOS", false),
        ("5.1.04", "CARTERA", false),
        ("5.1.04.20", "MICROCREDITO", false),
        ("5.1.04.20.05", "CARTERA MICROCREDITO", true),
        ("5.4", "OTROS INGRESOS", false),
        ("5.4.90", "OTROS", false),
        ("5.4.90.05", "DIVERSOS", false),
        ("5.4.90.05.05", "INGRESO DE NUEVOS SOCIOS", true),
        ("5.4.90.05.10", "INGRESO POR CARGOS DE CREDITO", true),
        ("1.4.99", "PROVISION DE CARTERA", false),
        ("1.4.99.05", "PROVISION ACUMULADA MICROCREDITO", true),
        ("4.4", "PROVISIONES", false),
        ("4.4.02", "CARTERA DE CREDITOS", false),
        ("4.4.02.05", "GASTO PROVISION MICROCREDITO", true),
    ];

    /// <summary>
    /// Cuenta de cada rol de aporte en el plan de prueba. Cada producto de aporte que crea una jornada recibe estos roles,
    /// que es la configuración que haría el contador.
    /// </summary>
    public static readonly (RolContableAporte Rol, string CuentaCodigo)[] RolesAporte =
    [
        (RolContableAporte.ReferenciaFondos, "1.1.01.05.05"),
        (RolContableAporte.CapitalSocial, "3.1.03.05.05"),
    ];

    /// <summary>
    /// Cuenta de cada rol de ahorro en el plan de prueba. Cada producto de ahorro que crea una jornada recibe estos roles,
    /// que es la configuración que haría el contador. Las cuentas de intereses siguen la estructura del catálogo de la SEPS.
    /// </summary>
    public static readonly (RolContableAhorro Rol, string CuentaCodigo)[] RolesAhorro =
    [
        (RolContableAhorro.ReferenciaFondos, "1.1.01.05.05"),
        (RolContableAhorro.Control, "2.1.01.35.05"),
        (RolContableAhorro.InteresSobreAhorros, "4.1.01.15.05"),
        (RolContableAhorro.InteresCausadoPorPagar, "2.5.01.90.10"),
        (RolContableAhorro.IngresosPorCargos, "5.4.90.05.05"),
        (RolContableAhorro.IngresosPorPenalidades, "5.4.90.05.05"),
        (RolContableAhorro.ControlSobregiro, "1.4.02.05"),
        (RolContableAhorro.PasivoPorEscheat, "2.5.90.90.30"),
    ];

    /// <summary>
    /// Cuenta de cada rol de crédito en el plan de prueba. Cada producto de crédito que crea una jornada recibe estos
    /// roles, que es la configuración que haría el contador.
    /// </summary>
    public static readonly (RolContableCredito Rol, string CuentaCodigo)[] RolesCredito =
    [
        (RolContableCredito.ReferenciaFondos, "1.1.01.05.05"),
        (RolContableCredito.CarteraDeCreditos, "1.4.02.05"),
        (RolContableCredito.InteresSobreCreditos, "5.1.04.20.05"),
        (RolContableCredito.InteresDeMora, "5.1.04.20.05"),
        (RolContableCredito.IngresosPorComisiones, "5.4.90.05.10"),
        (RolContableCredito.SobrepagoAFavorDelSocio, "2.5.90.90.20"),
        (RolContableCredito.GastoPorProvision, "4.4.02.05"),
        (RolContableCredito.ProvisionAcumulada, "1.4.99.05"),
    ];

    private static readonly (ActividadFinanciera Actividad, string CuentaCodigo)[] ActividadesFinancieras =
    [
        (ActividadFinanciera.EfectivoVentanilla, "1.1.01.05.05"),
        (ActividadFinanciera.FondoOrigen, "1.1.01.05.05"),
        (ActividadFinanciera.DividendosPorPagar, "2.5.90.90.30"),
        (ActividadFinanciera.ExcedentesPorDistribuir, "3.6.01.05"),
    ];

    /// <summary>
    /// Deja un producto de aporte creado directamente en la base como lo dejaría el contador: con los roles del plan de
    /// prueba y habilitado. Se agrega al contexto; quien llama guarda los cambios.
    /// </summary>
    public static void HabilitarAporte(SicafinDbContext context, ProductoAporte producto)
    {
        foreach (var (rol, cuenta) in RolesAporte)
            context.MapeosRolAporte.Add(MapeoRolAporte.Crear(producto.Id, rol, cuenta));
        producto.Habilitar();
    }

    /// <summary>
    /// Deja un producto de crédito creado directamente en la base como lo dejaría el contador: con los roles del plan de
    /// prueba y habilitado. Se agrega al contexto; quien llama guarda los cambios.
    /// </summary>
    public static void HabilitarCredito(SicafinDbContext context, ProductoCredito producto)
    {
        foreach (var (rol, cuenta) in RolesCredito)
            context.MapeosRolCredito.Add(MapeoRolCredito.Crear(producto.Id, rol, cuenta));
        producto.Habilitar();
    }

    /// <summary>Aplica el plan de prueba a un arranque recién hecho y devuelve el mismo resultado.</summary>
    public static BootstrapResult Con(BootstrapResult boot)
    {
        using var ambito = boot.Services.CreateScope();
        Aplicar(ambito.ServiceProvider.GetRequiredService<SicafinDbContext>());
        return boot;
    }

    /// <summary>Carga el plan, los mapeos, las actividades y los tramos de prueba en una base recién arrancada. Idempotente.</summary>
    public static void Aplicar(SicafinDbContext context)
    {
        foreach (var (codigo, nombre, posteable) in Cuentas)
            if (!context.CuentasContables.Any(c => c.Codigo == codigo))
                context.CuentasContables.Add(CuentaContable.Crear(codigo, nombre, posteable));

        foreach (var (actividad, cuentaCodigo) in ActividadesFinancieras)
            if (!context.MapeosActividadFinanciera.Any(m => m.Actividad == actividad))
                context.MapeosActividadFinanciera.Add(MapeoActividadFinanciera.Crear(actividad, cuentaCodigo));

        context.SaveChanges();

        var iva = context.GruposImpuestos.First(g => g.Nombre == "IVA");
        if (iva.Tramos.Count == 0)
            iva.AgregarTramo("IVA 15%", 15m, new DateOnly(2024, 4, 1), null, "1.1.01.05.05", "2.5.05.05");

        var retencion = context.GruposImpuestos.First(g => g.Nombre == GrupoImpuesto.NombreRetencionRenta);
        if (retencion.Tramos.Count == 0)
            retencion.AgregarTramo("Retención 2%", 2m, new DateOnly(2024, 1, 1), null, "4.1.01.15.05", "2.5.05.10");

        foreach (var medio in context.MediosPago.ToList())
            if (!context.MapeosMedioPagoCuenta.Any(m => m.MedioPagoId == medio.Id))
                context.MapeosMedioPagoCuenta.Add(MapeoMedioPagoCuenta.Crear(medio.Id, "1.1.01.05.05"));

        context.SaveChanges();
    }
}
