using Microsoft.EntityFrameworkCore;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Domain.Contabilidad;

internal sealed partial class Phase1
{
    private const string Cash = "1.1.01.05.01", Vault = "1.1.01.05.02", Bank = "1.1.03.05.01";
    private const string Fees = "5.4.90.05.01", InterestExpense = "4.1.01.15.01", InterestPayable = "2.5.01.90.10";
    private const string InterestIncome = "5.1.04.20.01", LateIncome = "5.1.04.20.02";
    private const string ProvisionExpense = "4.4.02.05.01", Provision = "1.4.99.05.01", Overpayment = "2.5.90.90.20";
    private const string Dividend = "2.5.90.90.30", Escheat = "2.5.90.90.40", SocialCapital = "3.1.03.05.01", Surplus = "3.6.01.05.01";
    private static readonly (string Code, string Name)[] Leaves =
    [
        (Cash, "Efectivo de ventanillas"), (Vault, "Efectivo de bóveda"), (Bank, "Cuenta bancaria operativa"),
        ("1.1.03.05.02", "Transferencias pendientes de compensación"),
        ("1.4.02.05.01", "Cartera Consumo Familiar"), ("1.4.02.05.02", "Cartera Impulso Productivo"), ("1.4.02.05.03", "Cartera Mejora de Vivienda"),
        ("1.4.02.05.04", "Sobregiros de ahorro"), (Provision, "Provisión acumulada de cartera"),
        ("2.1.01.35.01", "Depósitos Ahorro Solidario"), ("2.1.01.35.02", "Depósitos Ahorro Programado"),
        ("2.1.03.15.01", "Depósitos Horizonte 90"), ("2.1.03.20.01", "Depósitos Horizonte 180"),
        (InterestPayable, "Intereses de ahorro por pagar"), ("2.5.05.05", "Impuesto sobre comisiones por pagar"), ("2.5.05.10", "Retención sobre intereses por pagar"),
        (Overpayment, "Valores a favor de socios"), (Dividend, "Dividendos por pagar"), (Escheat, "Saldos de cuentas abandonadas"),
        ("2.9.01.90.01", "Transferencias entre cuentas en tránsito"), (SocialCapital, "Certificados de aportación"),
        (Surplus, "Excedentes por distribuir"), ("3.6.01.05.02", "Contrapartida de saldos iniciales"),
        (InterestExpense, "Intereses sobre depósitos de socios"), (ProvisionExpense, "Gasto por provisión de cartera"),
        (InterestIncome, "Intereses de cartera de créditos"), (LateIncome, "Intereses de mora de créditos"), (Fees, "Ingresos por servicios y cargos"),
        ("4.5.90.05.01", "Papelería y útiles de oficina"), ("2.5.90.90.50", "Proveedores de servicios administrativos")
    ];
    private async Task PrepareAccountsAsync()
    {
        var nodes = new Dictionary<string, (string Name, bool Leaf)>(StringComparer.Ordinal);
        foreach (var leaf in Leaves)
        {
            var parts = leaf.Code.Split('.');
            for (var level = 1; level <= parts.Length; level++)
            {
                var code = string.Join('.', parts.Take(level));
                nodes.TryAdd(code, (level == parts.Length ? leaf.Name : GroupName(code), level == parts.Length));
            }
        }
        foreach (var (code, spec) in nodes.OrderBy(n => n.Key.Count(c => c == '.')).ThenBy(n => n.Key, StringComparer.Ordinal))
        {
            var existing = await ReadAsync(db => db.CuentasContables.SingleOrDefaultAsync(c => c.Codigo == code));
            var allowsManual = code is "4.5.90.05.01" or "2.5.90.90.50";
            if (existing is null) await DoAsync(new CrearCuentaContable(code, spec.Name, spec.Leaf, Actor, PermiteAsientoManual: allowsManual));
            else if (existing.Posteable != spec.Leaf || existing.Nombre != spec.Name || !existing.Activa)
                throw new InvalidOperationException($"La cuenta {code} ya existe con una definición diferente; no se sobrescribe.");
        }
        var methods = await ReadAsync(db => db.MediosPago.AsNoTracking().ToListAsync());
        foreach (var method in methods)
            if (!await ReadAsync(db => db.MapeosMedioPagoCuenta.AnyAsync(m => m.MedioPagoId == method.Id)))
                await DoAsync(new CrearMapeoMedioPago(method.Id, method.EsEfectivo ? Cash : Bank, Actor));
        foreach (var activity in Enum.GetValues<ActividadFinanciera>())
        {
            var account = activity switch
            {
                ActividadFinanciera.ActivoTransferencia => "1.1.03.05.02", ActividadFinanciera.PasivoTransferencia => "2.9.01.90.01",
                ActividadFinanciera.EfectivoBovedaPrincipal => Vault, ActividadFinanciera.EfectivoVentanilla => Cash,
                ActividadFinanciera.FondoOrigen => Bank, ActividadFinanciera.DividendosPorPagar => Dividend,
                ActividadFinanciera.BalanceInicialContra => "3.6.01.05.02", ActividadFinanciera.ExcedentesPorDistribuir => Surplus,
                _ => throw new InvalidOperationException("Actividad no configurada.")
            };
            if (!await ReadAsync(db => db.MapeosActividadFinanciera.AnyAsync(m => m.Actividad == activity)))
                await DoAsync(new CrearMapeoActividadFinanciera(activity, account, Actor));
        }
    }
    private static string GroupName(string code) => code switch
    {
        "1" => "Activo", "2" => "Pasivo", "3" => "Patrimonio", "4" => "Gastos", "5" => "Ingresos",
        "1.1" => "Fondos disponibles", "1.4" => "Cartera de créditos", "2.1" => "Obligaciones con socios",
        "2.5" => "Cuentas por pagar", "2.9" => "Otros pasivos", "3.1" => "Capital social", "3.6" => "Resultados",
        "4.1" => "Intereses causados", "4.4" => "Provisiones", "4.5" => "Gastos de operación", "4.5.90" => "Gastos administrativos", "4.5.90.05" => "Suministros de oficina", "5.1" => "Intereses ganados", "5.4" => "Otros ingresos",
        "1.1.01" => "Caja", "1.1.01.05" => "Efectivo", "1.1.03" => "Bancos", "1.1.03.05" => "Depósitos bancarios",
        "1.4.02" => "Cartera vigente", "1.4.02.05" => "Capital de créditos", "1.4.99" => "Provisiones acumuladas", "1.4.99.05" => "Provisión de cartera",
        "2.1.01" => "Depósitos a la vista", "2.1.01.35" => "Libretas de ahorro", "2.1.03" => "Depósitos a plazo",
        "2.1.03.15" => "Plazo de 61 a 90 días", "2.1.03.20" => "Plazo de 91 a 180 días",
        "2.5.01" => "Intereses por pagar", "2.5.01.90" => "Intereses de socios", "2.5.05" => "Impuestos por pagar",
        "2.5.90" => "Otras obligaciones", "2.5.90.90" => "Obligaciones con socios y terceros",
        "2.9.01" => "Fondos en tránsito", "2.9.01.90" => "Transferencias de socios",
        "3.1.03" => "Aportes de socios", "3.1.03.05" => "Certificados", "3.6.01" => "Excedentes", "3.6.01.05" => "Resultados acumulados",
        "4.1.01" => "Intereses de depósitos", "4.1.01.15" => "Intereses sobre ahorros", "4.4.02" => "Provisión de créditos", "4.4.02.05" => "Provisión de la cartera",
        "5.1.04" => "Intereses de créditos", "5.1.04.20" => "Ingresos de cartera", "5.4.90" => "Ingresos por servicios", "5.4.90.05" => "Servicios y cargos",
        _ => throw new InvalidOperationException("Falta nombre de la cuenta agrupadora " + code)
    };
}
