internal sealed partial class Phase3
{
    private static int Priority(string action) => action switch
    {
        "Request" => 10, "Approve" => 20, "Activate" or "Dpf" => 30, "Deposit" => 40,
        "ApoOpen" => 10, "ApoBuy" => 40, "ApoClose" => 50, "ApoSeed" => 70, "ApoDeclare" => 80, "ApoPaySavings" or "ApoPayCash" => 85,
        "LoanRequest" => 10, "LoanBuro" => 20, "LoanRetireGuarantor" => 25, "LoanApprove" or "LoanReject" => 30, "LoanDisburse" => 35,
        "LoanFee" => 36, "LoanPay" => 40, "LoanReverse" => 41, "LoanRepay" => 42,
        "HistoryInterest" => 120, "HistoryMora" => 121, "HistoryProvision" => 122, "HistoryDevengo" => 123,
        "Withdraw" => 50, "Transfer" => 60, "Charge" => 70, "Interest" => 80,
        "Hold" => 90, "Release" => 91, "Block" => 95, "Close" => 100, "Activity" => 110, _ => 20
    };
    private void BuildPlan()
    {
        var history = cut.AddMonths(-18);
        var zero = new[] { 20, 40, 60 };
        for (var i = 1; i <= 82; i++)
        {
            var person = people.Single(p => p.Escenario == $"S{i:000}");
            var key = $"V{i:000}";
            accounts.Add(new(key, person.Escenario, "Ahorro Solidario", "Activa", i <= 68 ? "Normal" : i <= 78 ? "Inactiva" : "Dormida"));
            var opening = zero.Contains(i) ? cut.AddDays(-20) : history.AddDays(100);
            if (opening < person.FechaIngreso.AddDays(2)) opening = person.FechaIngreso.AddDays(2);
            events.Add(new(key + "-solicitud", opening, "Request", key));
            events.Add(new(key + "-aprobacion", opening.AddDays(1), "Approve", key, Actor: "valeria.rios"));
            var initial = zero.Contains(i) ? 0m : i == 1 ? 11000m : 100m + i * 25m;
            events.Add(new(key + "-activacion", opening.AddDays(2), "Activate", key, initial));
            if (zero.Contains(i)) continue;
            if (i <= 68)
            {
                foreach (var offset in new[] { 25, 15, 5 })
                {
                    var date = cut.AddDays(-offset);
                    if (date < opening.AddDays(2)) continue;
                    events.Add(new(key + "-ingreso-" + offset, date, "Deposit", key, 15m + i * 1.25m, Bank: i % 7 == 0));
                    if (i % 4 == 0) events.Add(new(key + "-retiro-" + offset, date.AddDays(1), "Withdraw", key, 10m + i));
                }
            }
            else events.Add(new(key + "-ultimo-ingreso", cut.AddDays(i <= 78 ? -45 : -120), "Deposit", key, 25m + i));
        }
        for (var i = 1; i <= 8; i++)
        {
            var key = $"D{i:000}"; var months = i % 2 == 0 ? 6 : 3;
            accounts.Add(new(key, $"S{i:000}", $"DPF Horizonte {months * 30}", "Activa"));
            var opening = cut.AddDays(i <= 5 ? -(months * 30 - 25 - i) : -(months * 30 + 15 + i));
            events.Add(new(key + "-constitucion", opening, "Dpf", key, i == 1 ? 10000m : 500m + i * 450m, Actor: "andres.jaramillo"));
        }
        for (var i = 1; i <= 8; i++)
        {
            var key = $"R{i:000}";
            var state = i <= 4 ? "PendienteAprobacion" : i <= 6 ? "Aprobada" : i == 7 ? "Rechazada" : "Desistida";
            accounts.Add(new(key, $"S{20 + i:000}", "Ahorro Programado", state));
            events.Add(new(key + "-solicitud", cut.AddDays(-7), "Request", key));
            if (i >= 5) events.Add(new(key + "-decision", cut.AddDays(-6), i <= 6 ? "Approve" : i == 7 ? "Reject" : "WithdrawRequest", key, Actor: i == 8 ? "mariana.ponce" : "valeria.rios"));
        }
        foreach (var i in new[] { 99, 100 })
        {
            var key = $"V{i:000}"; var person = people.Single(p => p.Escenario == $"S{i:000}");
            var date = person.FechaIngreso.AddDays(3);
            accounts.Add(new(key, person.Escenario, "Ahorro Solidario", "Cerrada", i == 99 ? "Abandonada" : "Normal"));
            events.Add(new(key + "-solicitud", date, "Request", key));
            events.Add(new(key + "-aprobacion", date.AddDays(1), "Approve", key, Actor: "valeria.rios"));
            events.Add(new(key + "-activacion", date.AddDays(2), "Activate", key, i == 99 ? 320m : 480m));
            if (i == 100) events.Add(new(key + "-cierre", cut.AddDays(-40), "Close", key));
        }
        events.Add(new("traspaso-familiar", cut.AddDays(-12), "Transfer", "V001", 175m, "V002"));
        events.Add(new("traspaso-ahorro", cut.AddDays(-10), "Transfer", "V003", 85m, "V004"));
        events.Add(new("reposicion-libreta", cut.AddDays(-8), "Charge", "V005", 2m));
        events.Add(new("interes-libreta", cut.AddDays(-3), "Interest", "V006", Actor: "diego.cedeno"));
        events.Add(new("reserva-documental", cut.AddDays(-2), "Hold", "V010", 150m, Actor: "valeria.rios"));
        events.Add(new("reserva-compromiso", cut.AddDays(-2), "Hold", "V014", 100m, Actor: "valeria.rios"));
        events.Add(new("reserva-liberada", cut.AddDays(-2), "Hold", "V013", 50m, Actor: "valeria.rios"));
        events.Add(new("liberacion-reserva", cut.AddDays(-1), "Release", "V013", Other: "reserva-liberada", Actor: "valeria.rios"));
        events.Add(new("restriccion-retiros", cut.AddDays(-1), "Block", "V011", Other: "Debitos", Actor: "valeria.rios"));
        events.Add(new("restriccion-depositos", cut.AddDays(-1), "Block", "V012", Other: "Creditos", Actor: "valeria.rios"));
        events.Add(new("clasificacion-al-corte", cut, "Activity", "V099", Actor: "diego.cedeno"));
        if (accounts.Count != 100 || events.Select(e => e.Key).Distinct().Count() != events.Count)
            throw new InvalidOperationException("Plan de ahorros inconsistente.");
        foreach (var entry in events)
        {
            var owner = accounts.Single(a => a.Key == entry.Account).Person;
            if (entry.Date < people.Single(p => p.Escenario == owner).FechaIngreso || entry.Date > cut)
                throw new InvalidOperationException("Evento fuera de la vida del socio: " + entry.Key);
        }
    }
}
