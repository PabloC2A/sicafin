using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Domain.Creditos;

internal sealed partial class Phase3
{
    private static IQueryable<Credito> Credits(SICAFIN.Infrastructure.Persistence.SicafinDbContext db) => db.Creditos.AsNoTracking().AsSplitQuery()
        .Include(c => c.Cuotas.OrderBy(q => q.Numero)).Include(c => c.CuotasRetiradas.OrderBy(q => q.Numero))
        .Include(c => c.Garantes.OrderBy(g => g.Id)).Include(c => c.Garantias.OrderBy(g => g.Descripcion))
        .Include(c => c.Transacciones.OrderBy(t => t.Secuencia)).Include(c => c.Cargos.OrderBy(x => x.Id));
    private async Task<Credito> Loan(string key) => await Read(db => Credits(db).SingleAsync(c => c.Id == ids[key]));
    private async Task<Guid> ExecuteLoanAsync(Entry entry)
    {
        var plan = creditPlans.Single(p => p.Key == entry.Account); var i = int.Parse(plan.Key.AsSpan(1), System.Globalization.CultureInfo.InvariantCulture);
        if (entry.Action == "LoanRequest")
        {
            if (ids.TryGetValue(plan.Key, out var existing)) return existing;
            var guarantors = new List<GaranteSolicitado>();
            if (plan.Product != "Consumo Familiar" || i is >= 46 and <= 48 || i % 6 == 0)
                guarantors.Add(new(ids[$"S{69 + i % 14:000}"], plan.Amount));
            if (i == 4) guarantors.Add(new(ids["S074"], plan.Amount));
            if (i == 3) guarantors.Add(new(Guid.Empty, plan.Amount, TipoGarante.Externo, "Elena Beatriz Solórzano Viteri", ExternalDocument()));
            GarantiaSolicitada[] warranties = plan.Product == "Mejora de Vivienda" || i % 5 == 0
                ? [new("Bienes y equipamiento del hogar o negocio declarados por el socio", plan.Amount * 1.5m)] : [];
            var id = await Send(new SolicitarCredito(ids[plan.Person], ids[plan.Product], plan.Amount, plan.Months, entry.Actor, guarantors, warranties), entry.Actor);
            ids[plan.Key] = id; return id;
        }
        var loan = await Loan(plan.Key);
        switch (entry.Action)
        {
            case "LoanBuro":
                var existing = await Read(db => db.Set<VerificacionBuro>().AsNoTracking().SingleOrDefaultAsync(b => b.CreditoId == loan.Id && b.Fuente == "Evaluación interna"));
                if (existing is not null) return existing.Id;
                var score = i >= 68 ? 510 + i % 3 * 10 : i is >= 46 and <= 48 ? 560 : 660 + i * 13 % 180;
                var response = JsonSerializer.Serialize(new { expediente = plan.Key, destino = plan.Purpose, ingresoMensualDeclarado = 800m + plan.Amount * 0.15m, actividad = i % 2 == 0 ? "Comercio y servicios" : "Trabajo independiente", evaluacion = "Revisión documental de la cooperativa" });
                return await Send(new RegistrarVerificacionBuro(loan.Id, "Evaluación interna", score, response, 600, entry.Actor), entry.Actor);
            case "LoanRetireGuarantor":
                var index = loan.Garantes.ToList().FindIndex(g => g.ClienteId == ids[entry.Other!]);
                if (loan.Garantes[index].Estado != EstadoGarante.Activo) return loan.Id;
                return await Send(new RetirarGarante(loan.Id, index, entry.Actor), entry.Actor);
            case "LoanApprove":
                if (loan.Estado != EstadoCredito.Solicitado) return loan.Id;
                return await Send(new AprobarCredito(loan.Id, entry.Actor), entry.Actor);
            case "LoanReject":
                if (loan.Estado == EstadoCredito.Rechazado) return loan.Id;
                return await Send(new RechazarCredito(loan.Id, "La capacidad de pago documentada no sostiene la operación solicitada.", entry.Actor), entry.Actor);
            case "LoanDisburse":
                if (loan.Estado == EstadoCredito.Activo) return loan.Id;
                return await Send(new DesembolsarCredito(loan.Id, cash, entry.Actor, await EnsureTurnAsync(entry.Actor)), entry.Actor);
            default: throw new InvalidOperationException("Evento de crédito no soportado.");
        }
    }
    private static string ExternalDocument()
    {
        const string prefix = "092020101"; var total = 0;
        for (var i = 0; i < prefix.Length; i++) { var value = (prefix[i] - '0') * (i % 2 == 0 ? 2 : 1); total += value > 9 ? value - 9 : value; }
        return prefix + ((10 - total % 10) % 10).ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
}
