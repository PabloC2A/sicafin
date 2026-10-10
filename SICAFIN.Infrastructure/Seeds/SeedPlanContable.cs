using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Infrastructure.Seeds;

/// <summary>
/// Plan contable mínimo SEPS para operar (cuentas que usa CTACONTABLE del
/// legacy más sus agrupadoras). Idempotente por código.
/// </summary>
internal static class SeedPlanContable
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

    private static readonly (string Operacion, string Debe, string Haber, string Descripcion)[] Mapeos =
    [
        ("DEAH", "1.1.01.05.05", "2.1.01.35.05", "Depósito de ahorros"),
        ("REAH", "2.1.01.35.05", "1.1.01.05.05", "Retiro de ahorros"),
        ("NCAH", "1.1.01.05.05", "2.1.01.35.05", "Nota de crédito de ahorros"),
        ("NDAH", "2.1.01.35.05", "5.4.90.05.05", "Nota de débito de ahorros"),
        ("DECE", "1.1.01.05.05", "3.1.03.05.05", "Depósito de certificados"),
        ("NCCE", "1.1.01.05.05", "3.1.03.05.05", "Nota de crédito de certificados"),
        ("INGR", "1.1.01.05.05", "5.4.90.05.05", "Cuota de ingreso"),
        ("AHCE", "2.1.01.35.05", "3.1.03.05.05", "Traspaso ahorro a certificado"),
        ("INAH", "4.1.01.15.05", "2.1.01.35.05", "Interés de ahorros"),
        ("INCE", "4.1.01.15.05", "3.1.03.05.05", "Interés de certificados"),
        ("DECR", "1.4.02.05", "1.1.01.05.05", "Desembolso de crédito"),
        ("PCCR", "1.1.01.05.05", "1.4.02.05", "Pago de capital de crédito"),
        ("INCR", "1.1.01.05.05", "5.1.04.20.05", "Interés cobrado de crédito"),
        ("MOCR", "1.1.01.05.05", "5.1.04.20.05", "Mora cobrada de crédito"),
        ("PGCA", "1.1.01.05.05", "5.4.90.05.05", "Pago de cargo de cliente"),
        ("CGCR", "1.1.01.05.05", "5.4.90.05.10", "Cargo de crédito cobrado"),
        ("SBCR", "1.1.01.05.05", "2.5.90.90.20", "Valor a favor del socio"),
        ("PRCR", "4.4.02.05", "1.4.99.05", "Provisión de cartera"),
        ("RTAH", "2.1.01.35.05", "2.5.05.10", "Retención sobre interés de ahorros"),
        ("EXAP", "3.6.01.05", "2.5.90.90.30", "Excedentes por distribuir"),
        ("PGEX", "2.5.90.90.30", "1.1.01.05.05", "Pago de excedentes"),
        ("DVAP", "3.1.03.05.05", "1.1.01.05.05", "Devolución de aportes"),
    ];

    /// <summary>Actividades financieras globales (equiv. FinancialActivityAccount). Hoy: la caja de ventanilla.</summary>
    private static readonly (ActividadFinanciera Actividad, string CuentaCodigo)[] ActividadesFinancieras =
    [
        (ActividadFinanciera.EfectivoVentanilla, "1.1.01.05.05"),
    ];

    public static async Task AsegurarAsync(SicafinDbContext context, CancellationToken ct = default)
    {
        foreach (var (codigo, nombre, posteable) in Cuentas)
        {
            var existe = await context.CuentasContables.AnyAsync(c => c.Codigo == codigo, ct);
            if (!existe)
                await context.CuentasContables.AddAsync(CuentaContable.Crear(codigo, nombre, posteable), ct);
        }

        foreach (var (operacion, debe, haber, descripcion) in Mapeos)
        {
            var existe = await context.MapeosContables.AnyAsync(
                m => m.Operacion == operacion && m.ProductoId == MapeoContable.Global, ct);
            if (!existe)
                await context.MapeosContables.AddAsync(
                    MapeoContable.Crear(MapeoContable.Global, operacion, debe, haber, descripcion), ct);
        }

        foreach (var (actividad, cuentaCodigo) in ActividadesFinancieras)
        {
            var existe = await context.MapeosActividadFinanciera.AnyAsync(m => m.Actividad == actividad, ct);
            if (!existe)
                await context.MapeosActividadFinanciera.AddAsync(
                    MapeoActividadFinanciera.Crear(actividad, cuentaCodigo), ct);
        }

        await context.SaveChangesAsync(ct);
    }

    public static async Task AsegurarPeriodoActualAsync(SicafinDbContext context, CancellationToken ct = default)
    {
        // Hora local, como la fecha operativa del sistema: con UTC, pasadas las 19:00 del último día del mes se
        // aseguraría el período del mes siguiente y las operaciones de esa tarde quedarían sin período.
        var hoy = DateOnly.FromDateTime(DateTime.Now);
        var existe = await context.PeriodosContables
            .AnyAsync(p => p.Anio == hoy.Year && p.Mes == hoy.Month, ct);

        if (!existe)
        {
            await context.PeriodosContables.AddAsync(PeriodoContable.Crear(hoy.Year, hoy.Month), ct);
            await context.SaveChangesAsync(ct);
        }
    }
}
