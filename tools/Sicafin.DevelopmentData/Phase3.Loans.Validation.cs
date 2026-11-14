using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Domain.Creditos;
using SICAFIN.Infrastructure.Persistence;

internal sealed partial class Phase3
{
    internal static async Task<string> CreditFingerprintAsync(SicafinDbContext db)
    {
        var credits = await Credits(db).OrderBy(c => c.Id).ToListAsync();
        var bureau = await db.Set<VerificacionBuro>().AsNoTracking().OrderBy(b => b.Id).ToListAsync();
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { Creditos = credits, Buro = bureau })));
    }
    private async Task ValidateLoansAsync()
    {
        if (includeHistory) { await ValidateHistoryLoansAsync(); return; }
        var all = await Read(db => Credits(db).ToListAsync());
        var ledger = await Read(db => db.AsientosContables.AsNoTracking().Include(a => a.Partidas).ToListAsync());
        var turns = await Read(db => db.TurnosCaja.AsNoTracking().Include(t => t.Movimientos).ToListAsync());
        var bureau = await Read(db => db.Set<VerificacionBuro>().AsNoTracking().ToListAsync());
        if (all.Count != 70 || all.Select(c => c.ClienteId).Distinct().Count() != 68 || bureau.Count != 70) throw new InvalidOperationException("Expedientes incompletos.");
        var paymentPlan = new List<object>();
        foreach (var spec in creditPlans)
        {
            var credit = all.Single(c => c.Id == ids[spec.Key]);
            var expectedState = spec.FinalState == "Pagado" ? "Activo" : spec.FinalState;
            if (credit.ClienteId != ids[spec.Person] || credit.ProductoCreditoId != ids[spec.Product] || credit.MontoSolicitado != spec.Amount
                || credit.PlazoMeses != spec.Months || credit.Estado.ToString() != expectedState || credit.FechaSolicitud != spec.RequestDate)
                throw new InvalidOperationException("Identidad o condiciones incorrectas en " + spec.Key);
            if (credit.CreadoPor != "lucia.santillan" || credit.FechaAprobacion < credit.FechaSolicitud || credit.FechaDesembolso < credit.FechaAprobacion)
                throw new InvalidOperationException("Actor o secuencia de fechas incorrectos.");
            if (credit.Estado is EstadoCredito.Activo or EstadoCredito.Aprobado)
            {
                if (credit.AprobadoPor != "esteban.alcivar" || credit.Cuotas.Count != spec.Months || credit.Cuotas.Sum(q => q.Capital) != credit.MontoAprobado
                    || credit.Cuotas.Any(q => q.Capital <= 0 || q.CapitalPagado != 0 || q.InteresPagado != 0))
                    throw new InvalidOperationException("Cronograma o aprobación incorrectos.");
                if (credit.RequiereGarante && credit.Garantes.All(g => g.Estado != EstadoGarante.Activo)) throw new InvalidOperationException("Crédito sin su garante exigido.");
            }
            if (credit.Estado == EstadoCredito.Activo)
            {
                var movement = credit.Transacciones.Single();
                if (movement.Tipo != TipoTransaccionCredito.Desembolso || movement.Monto != spec.Amount || movement.Fecha != spec.DisbursementDate || movement.UsuarioId != "valeria.rios")
                    throw new InvalidOperationException("Desembolso incorrecto.");
                var turn = turns.Single(t => t.Id == movement.TurnoId);
                if (!turn.Movimientos.Any(m => m.FechaValor == movement.Fecha && m.Monto == movement.Monto && m.Descripcion == "Desembolso " + credit.NumeroCredito))
                    throw new InvalidOperationException("Desembolso sin respaldo de caja.");
                var entry = ledger.Single(a => a.OrigenId == credit.Id && a.Origen == "CREDITO_DESEMBOLSO");
                if (entry.Fecha != movement.Fecha || entry.Partidas.Sum(p => p.Debe) != movement.Monto) throw new InvalidOperationException("Desembolso sin asiento conciliado.");
                var expectedTable = LoanTable(spec.Amount, spec.Product, spec.Months, spec.DisbursementDate!.Value);
                if (credit.Cuotas.Where((q, index) => q.Vencimiento != expectedTable[index].Vencimiento || q.Capital != expectedTable[index].Capital || q.Interes != expectedTable[index].Interes).Any())
                    throw new InvalidOperationException("El cronograma no coincide con fecha real y calendario.");
                var pending = spec.FinalState == "Pagado" ? credit.Cuotas.Count + 1 : spec.TargetArrears == "Al día" ? credit.Cuotas.Count(q => q.Vencimiento <= delivery) + 1 : spec.FirstUnpaidAfterPayments;
                foreach (var quota in credit.Cuotas.Where(q => q.Numero < pending))
                    paymentPlan.Add(new { Credito = spec.Key, credit.NumeroCredito, spec.Person, quota.Numero, Fecha = quota.Vencimiento, Monto = quota.Total, Capital = quota.Capital, Interes = quota.Interes, Medio = "Transferencia", Ejecutado = false });
            }
            else if (credit.Transacciones.Count != 0) throw new InvalidOperationException("Crédito no desembolsado con transacciones.");
            if (bureau.Count(b => b.CreditoId == credit.Id) != 1) throw new InvalidOperationException("Evaluación asociada a otro expediente.");
        }
        foreach (var (product, account) in new[] { ("Consumo Familiar", "1.4.02.05.01"), ("Impulso Productivo", "1.4.02.05.02"), ("Mejora de Vivienda", "1.4.02.05.03") })
        {
            var capital = all.Where(c => c.ProductoCreditoId == ids[product] && c.Estado == EstadoCredito.Activo).Sum(c => c.SaldoCapital);
            var book = ledger.SelectMany(a => a.Partidas).Where(p => p.CuentaCodigo == account).Sum(p => p.Debe - p.Haber);
            if (capital != book) throw new InvalidOperationException("Capital activo no concilia con contabilidad: " + product);
        }
        var states = all.GroupBy(c => c.Estado.ToString()).ToDictionary(g => g.Key, g => g.Count());
        if (states.GetValueOrDefault("Activo") != 58 || states.GetValueOrDefault("Solicitado") != 5 || states.GetValueOrDefault("Aprobado") != 4 || states.GetValueOrDefault("Rechazado") != 3)
            throw new InvalidOperationException("Estados intermedios incorrectos.");
        var creditBefore = await Read(CreditFingerprintAsync); var moneyBefore = await CurrentFinancialIdentityAsync();
        async Task Reject<T>(MediatR.IRequest<SICAFIN.Domain.Common.Resultado<T>> command, string actor)
        { if ((await TrySend(command, actor)).EsExitoso) throw new InvalidOperationException("Debía rechazar " + command.GetType().Name); }
        await Reject(new DesembolsarCredito(ids["C001"], bank, "valeria.rios"), "valeria.rios");
        await Reject(new AprobarCredito(ids["C059"], "lucia.santillan"), "lucia.santillan");
        await Reject(new AgregarGarante(ids["C059"], ids["S059"], 1000m, "lucia.santillan"), "lucia.santillan");
        await Reject(new RechazarCredito(ids["C001"], "Revisión de solicitud", "esteban.alcivar"), "esteban.alcivar");
        await Reject(new DesembolsarCredito(ids["C064"], cash, "esteban.alcivar", turns.Single(t => t.Estado == SICAFIN.Domain.Caja.EstadoTurno.Abierto && t.OperadorUsuario == "mariana.ponce").Id), "esteban.alcivar");
        await Reject(new RegistrarVerificacionBuro(ids["C059"], "Evaluación interna", 1001, null, 600, "lucia.santillan"), "lucia.santillan");
        if (creditBefore != await Read(CreditFingerprintAsync) || moneyBefore != await CurrentFinancialIdentityAsync()) throw new InvalidOperationException("Un rechazo modificó el expediente o el dinero.");
        await File.WriteAllTextAsync(Path.Combine(output, "pagos-programados-fase6.json"), JsonSerializer.Serialize(new { Corte = delivery, Ejecutados = false, Pagos = paymentPlan }, JsonOptions));
        await File.WriteAllTextAsync(Path.Combine(output, "creditos-validados.json"), JsonSerializer.Serialize(new
        {
            Validado = true, Corte = delivery, Expedientes = 70, SociosConCredito = 68, EstadosActuales = states,
            CapitalActivo = all.Where(c => c.Estado == EstadoCredito.Activo).Sum(c => c.SaldoCapital), CapitalAprobadoSinDesembolso = all.Where(c => c.Estado == EstadoCredito.Aprobado).Sum(c => c.MontoAprobado),
            HuellaCreditos = creditBefore, Cronogramas = all.Count(c => c.Cuotas.Count > 0), EvaluacionesInternas = bureau.Count, PagosPreparados = paymentPlan.Count,
            PagosPendientesDeFase6 = true, LibroCajaContabilidadConciliados = true,
            Casos = creditPlans.Select(p => { var c = all.Single(c => c.Id == ids[p.Key]); var firstPending = c.Cuotas.FirstOrDefault(q => q.Numero == p.FirstUnpaidAfterPayments); return new
            { p.Key, p.Person, c.Id, c.NumeroCredito, c.ClienteId, p.Product, p.Amount, p.Months, p.Purpose, EstadoActual = c.Estado.ToString(), EstadoFinalPrevisto = p.FinalState,
                MoraPrevistaTrasPagos = p.TargetArrears, PrimeraImpagaPrevista = firstPending?.Vencimiento, DiasPrevistos = firstPending is null ? (int?)null : delivery.DayNumber - firstPending.Vencimiento.DayNumber,
                c.FechaSolicitud, c.FechaAprobacion, c.FechaDesembolso, c.SaldoCapital, Garantes = c.Garantes.Count, Garantias = c.Garantias.Count }; })
        }, JsonOptions));
    }
}
