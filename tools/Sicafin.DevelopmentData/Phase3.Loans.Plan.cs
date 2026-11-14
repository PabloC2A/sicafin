using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Creditos;

internal sealed partial class Phase3
{
    private sealed record CreditPlan(string Key, string Person, string Product, decimal Amount, int Months, string FinalState,
        string TargetArrears, string Purpose, DateOnly RequestDate, DateOnly? DisbursementDate, int FirstUnpaidAfterPayments);
    private readonly List<CreditPlan> creditPlans = [];
    private Func<DateOnly, bool>? loanHoliday;
    private bool loanShift;
    private async Task PrepareLoansAsync()
    {
        var calendar = await Read(db => db.Calendario.AsNoTracking().SingleAsync());
        var holidays = await Read(db => db.Feriados.AsNoTracking().Where(f => f.Activo).ToListAsync());
        loanHoliday = d => !calendar.EsLaborable(d.DayOfWeek) || holidays.Any(h => h.Contiene(d));
        loanShift = calendar.TrasladaVencimiento;
        foreach (var product in await Read(db => db.ProductosCredito.AsNoTracking().ToListAsync())) ids[product.Nombre] = product.Id;
        var busy = events.Where(e => !e.Bank && e.Action is "Activate" or "Deposit" or "Withdraw" or "Close" or "ApoBuy" or "ApoClose" or "ApoPayCash").Select(e => e.Date).ToHashSet();
        DateOnly Available(DateOnly date) { while (busy.Contains(date)) date = date.AddDays(1); return date; }
        for (var i = 1; i <= 70; i++)
        {
            var person = $"S{(i <= 68 ? i : i - 68):000}";
            var product = i == 1 || i % 15 == 0 ? "Mejora de Vivienda" : i == 2 || i % 4 == 0 ? "Impulso Productivo" : "Consumo Familiar";
            var amount = i == 1 ? 15000m : i == 2 ? 5000m : product == "Mejora de Vivienda" ? 3000m : product == "Impulso Productivo" ? 1000m + i % 7 * 100m : 500m + i % 8 * 125m;
            var months = i is >= 49 and <= 58 ? 3 + i % 4 : product == "Mejora de Vivienda" ? 24 : 12 + i % 2 * 6;
            var final = i <= 48 ? "Activo" : i <= 58 ? "Pagado" : i <= 63 ? "Solicitado" : i <= 67 ? "Aprobado" : "Rechazado";
            var bucket = i <= 24 ? "Al día" : i <= 29 ? "1–7" : i <= 34 ? "8–30" : i <= 40 ? "31–60" : i <= 45 ? "61–90" : i <= 48 ? ">90" : final;
            var purpose = product == "Mejora de Vivienda" ? "Adecuación y mantenimiento de la vivienda familiar" : product == "Impulso Productivo" ? "Compra de mercadería y equipo para el negocio familiar" : "Educación, salud y equipamiento del hogar";
            DateOnly? disburse = null; var unpaid = 0;
            if (i <= 24) disburse = Available(delivery.AddMonths(-5).AddDays(i % 14));
            else if (i <= 48)
            {
                var (minimum, maximum) = i <= 29 ? (1, 7) : i <= 34 ? (8, 30) : i <= 40 ? (31, 60) : i <= 45 ? (61, 90) : (91, 180);
                var desired = minimum + (i * 3 % (maximum - minimum + 1));
                var choices = new List<(DateOnly Date, int Number, int Distance)>();
                for (var date = delivery.AddMonths(-8); date <= delivery.AddDays(-35); date = date.AddDays(1))
                {
                    if (busy.Contains(date)) continue;
                    foreach (var line in LoanTable(amount, product, months, date).Where(q => q.Numero is >= 2 and <= 4))
                    {
                        var days = delivery.DayNumber - line.Vencimiento.DayNumber;
                        if (days >= minimum && days <= maximum) choices.Add((date, line.Numero, Math.Abs(days - desired) + Math.Abs(line.Numero - 3) * 10));
                    }
                }
                var choice = choices.OrderBy(c => c.Distance).ThenByDescending(c => c.Date).First(); disburse = choice.Date; unpaid = choice.Number;
            }
            else if (i <= 58) disburse = Available(cut.AddMonths(-18).AddDays(145 + i % 13));
            var requested = disburse?.AddDays(-6) ?? delivery.AddDays(-6);
            if (requested < people.Single(p => p.Escenario == person).FechaIngreso) throw new InvalidOperationException("Crédito anterior al alta: " + person);
            creditPlans.Add(new($"C{i:000}", person, product, amount, months, final, bucket, purpose, requested, disburse, unpaid));
            var key = $"C{i:000}";
            events.Add(new(key + "-solicitud", requested, "LoanRequest", key, amount, product, "lucia.santillan"));
            events.Add(new(key + "-evaluacion", requested.AddDays(1), "LoanBuro", key, Actor: "lucia.santillan"));
            if (i == 4) events.Add(new(key + "-retiro-garante", requested.AddDays(2), "LoanRetireGuarantor", key, Other: "S074", Actor: "lucia.santillan"));
            if (final != "Solicitado") events.Add(new(key + "-decision", requested.AddDays(3), final == "Rechazado" ? "LoanReject" : "LoanApprove", key, Actor: "esteban.alcivar"));
            if (disburse is { } dateValue) events.Add(new(key + "-desembolso", dateValue, "LoanDisburse", key, amount, Actor: "valeria.rios"));
        }
        var existing = await Read(db => db.Creditos.AsNoTracking().ToListAsync());
        foreach (var credit in existing)
        {
            var plan = creditPlans.SingleOrDefault(p => ids[p.Person] == credit.ClienteId && ids[p.Product] == credit.ProductoCreditoId && p.Amount == credit.MontoSolicitado && p.RequestDate == credit.FechaSolicitud);
            if (plan is null || ids.ContainsKey(plan.Key)) throw new InvalidOperationException("Expediente ajeno o ambiguo.");
            ids[plan.Key] = credit.Id;
        }
        if (creditPlans.Count != 70 || creditPlans.Select(p => p.Person).Distinct().Count() != 68) throw new InvalidOperationException("Manifiesto de crédito inconsistente.");
    }
    private IReadOnlyList<CalculadoraCredito.LineaConVencimiento> LoanTable(decimal amount, string product, int months, DateOnly date)
        => CalculadoraCredito.TablaFrancesaConVencimientos(amount, product == "Consumo Familiar" ? 14m : product == "Impulso Productivo" ? 18m : 12m, months, date, loanHoliday, loanShift);
}
