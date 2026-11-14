using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Domain.Creditos;

internal sealed partial class Phase3
{
    private readonly List<Entry> historyPayments = [];
    private async Task PrepareHistoryAsync()
    {
        // Los ingresos de ambas ventanillas tienen días distintos de los lotes originales.
        foreach (var offset in new[] { 23, 18, 13, 8, 3 })
        {
            var date = delivery.AddDays(-offset);
            var principal = events.FirstOrDefault(e => e.Date == date && !e.Bank && e.Action is "Activate" or "Deposit" or "Withdraw" or "Close" or "ApoBuy" or "ApoClose" or "ApoPayCash" or "LoanDisburse")?.Actor ?? "mariana.ponce";
            events.Add(new($"actividad-principal-{offset}", date, "Deposit", "V002", 35m + offset, Actor: principal));
            events.Add(new($"actividad-atencion-{offset}", date, "Deposit", "V003", 20m + offset, Actor: "andres.jaramillo"));
        }
        var reversalPlan = creditPlans.Single(p => p.Key == "C006");
        var reversalDay = LoanTable(reversalPlan.Amount, reversalPlan.Product, reversalPlan.Months, reversalPlan.DisbursementDate!.Value)[0].Vencimiento;
        // La supervisora registra y reversa en su propio turno; no se amplían permisos al cajero.
        for (var n = 0; n < events.Count; n++)
            if (events[n].Date == reversalDay && !events[n].Bank && events[n].Actor != "andres.jaramillo"
                && events[n].Action is "Activate" or "Deposit" or "Withdraw" or "Close" or "ApoBuy" or "ApoClose" or "ApoPayCash" or "LoanDisburse")
                events[n] = events[n] with { Actor = "valeria.rios" };
        string Actor(DateOnly date, bool attention = false) => attention ? "andres.jaramillo" : date == reversalDay ? "valeria.rios" : events.FirstOrDefault(e => e.Date == date && !e.Bank && e.Actor != "andres.jaramillo" && e.Action is "Activate" or "Deposit" or "Withdraw" or "Close" or "ApoBuy" or "ApoClose" or "ApoPayCash" or "LoanDisburse")?.Actor ?? "mariana.ponce";
        foreach (var plan in creditPlans.Where(p => p.DisbursementDate.HasValue))
        {
            var i = int.Parse(plan.Key.AsSpan(1), System.Globalization.CultureInfo.InvariantCulture);
            var schedule = LoanTable(plan.Amount, plan.Product, plan.Months, plan.DisbursementDate!.Value);
            var payable = schedule.Where(q => plan.FinalState == "Pagado" || (plan.FirstUnpaidAfterPayments > 0 ? q.Numero < plan.FirstUnpaidAfterPayments : q.Vencimiento <= delivery));
            foreach (var q in payable)
            {
                var cashPayment = i % 3 == 0 || i == 1;
                var actor = cashPayment ? Actor(q.Vencimiento, i % 5 == 0) : "diego.cedeno";
                var key = $"{plan.Key}-pago-{q.Numero:00}";
                var amount = q.Total + (i == 3 && q.Numero == 1 ? 5m : 0m);
                if (i == 1 && q.Numero == 1)
                {
                    var first = decimal.Truncate(amount * 50m) / 100m;
                    historyPayments.Add(new(key + "-a", q.Vencimiento, "LoanPay", plan.Key, first, Actor: actor));
                    historyPayments.Add(new(key + "-b", q.Vencimiento, "LoanPay", plan.Key, amount - first, Actor: actor));
                }
                else historyPayments.Add(new(key, q.Vencimiento, "LoanPay", plan.Key, amount, Actor: actor, Bank: !cashPayment));
                if (i == 6 && q.Numero == 1)
                {
                    events.Add(new(key + "-reverso", q.Vencimiento, "LoanReverse", plan.Key, Actor: actor));
                    historyPayments.Add(new(key + "-reingreso", q.Vencimiento, "LoanRepay", plan.Key, amount, Actor: actor));
                }
            }
            if (i == 25)
            {
                var pending = schedule.Single(q => q.Numero == plan.FirstUnpaidAfterPayments);
                historyPayments.Add(new(plan.Key + "-abono-parcial", pending.Vencimiento, "LoanPay", plan.Key, Math.Round(pending.Total / 3m, 2), Actor: "diego.cedeno", Bank: true));
            }
            if (i is 3 or 46)
            {
                var quota = i == 3 ? 1 : plan.FirstUnpaidAfterPayments;
                var date = schedule.Single(q => q.Numero == quota).Vencimiento;
                events.Add(new(plan.Key + "-cargo", date, "LoanFee", plan.Key, 5m, quota.ToString(System.Globalization.CultureInfo.InvariantCulture), "esteban.alcivar"));
            }
        }
        events.AddRange(historyPayments);
        events.Add(new("interes-mensual-ahorros", delivery, "HistoryInterest", "V001", Actor: "diego.cedeno"));
        events.Add(new("calificacion-mora", delivery, "HistoryMora", "C001", Actor: "valeria.rios"));
        events.Add(new("provision-cartera", delivery, "HistoryProvision", "C001", Actor: "diego.cedeno"));
        events.Add(new("devengo-creditos", delivery, "HistoryDevengo", "C001", Actor: "diego.cedeno"));
        await File.WriteAllTextAsync(Path.Combine(output,"pagos-planificados.json"), JsonSerializer.Serialize(historyPayments.OrderBy(p => p.Date).ThenBy(p => Priority(p.Action)).ThenBy(p => p.Key), JsonOptions));
    }
    private async Task<Guid> ExecuteHistoryAsync(Entry entry)
    {
        switch (entry.Action)
        {
            case "HistoryInterest": await Send(new EjecutarInteresMensual(entry.Actor), entry.Actor); return Guid.Empty;
            case "HistoryMora": await Send(new CalificarMoraDiaria(entry.Actor), entry.Actor); return Guid.Empty;
            case "HistoryProvision": await Send(new GenerarProvisionDiaria(entry.Actor), entry.Actor); return Guid.Empty;
            case "HistoryDevengo":
                var month = delivery.AddMonths(-1); await Send(new GenerarDevengoMensual(month.Year, month.Month, entry.Actor), entry.Actor); return Guid.Empty;
        }
        var credit = await Loan(entry.Account);
        if (entry.Action == "LoanFee")
        {
            var quota = int.Parse(entry.Other!, System.Globalization.CultureInfo.InvariantCulture);
            if (credit.Cargos.Any(c => c.Nombre == "Gastos administrativos de crédito" && c.CuotaNumero == quota)) return credit.Id;
            var fee = await Read(db => db.Cargos.Where(c => c.Nombre == "Gastos administrativos de crédito").Select(c => c.Id).SingleAsync());
            await Send(new AplicarCargoCredito(credit.Id, fee, "Gastos administrativos de crédito", TipoCargoCredito.GastoCobranza, MomentoCargoCredito.Cuota, entry.Amount, entry.Actor, quota), entry.Actor); return credit.Id;
        }
        if (entry.Action == "LoanReverse")
        {
            if (credit.Transacciones.Any(t => t.Tipo == TipoTransaccionCredito.Reversion)) return credit.Id;
            return await Send(new ReversarPagoCredito(credit.Id, "Corrección de un cobro registrado y posterior reingreso", entry.Actor, await EnsureTurnAsync(entry.Actor)), entry.Actor);
        }
        var prior = historyPayments.OrderBy(p => p.Date).ThenBy(p => Priority(p.Action)).ThenBy(p => p.Key, StringComparer.Ordinal).TakeWhile(p => p.Key != entry.Key)
            .Count(p => p.Account == entry.Account && p.Date == entry.Date && p.Amount == entry.Amount && p.Actor == entry.Actor && p.Bank == entry.Bank);
        var method = entry.Bank ? bank : cash;
        if (credit.Transacciones.Count(t => t.Tipo == TipoTransaccionCredito.Pago && t.Fecha == entry.Date && t.Monto == entry.Amount && t.UsuarioId == entry.Actor && t.MedioPagoId == method) > prior) return credit.Id;
        return await Send(new PagarCuota(credit.Id, entry.Amount, method, entry.Actor, entry.Bank ? null : await EnsureTurnAsync(entry.Actor),
            Referencia: entry.Bank ? $"TR-{entry.Date:yyyyMMdd}-{entry.Key}" : null, Banco: entry.Bank ? "Banco del Litoral" : null), entry.Actor);
    }
}
