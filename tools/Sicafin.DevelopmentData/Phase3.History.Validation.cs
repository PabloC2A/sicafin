using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Domain.Creditos;

internal sealed partial class Phase3
{
    private async Task ValidateHistoryLoansAsync()
    {
        var all = await Read(db => Credits(db).ToListAsync());
        var ledger = await Read(db => db.AsientosContables.AsNoTracking().Include(a => a.Partidas).ToListAsync());
        var turns = await Read(db => db.TurnosCaja.AsNoTracking().Include(t => t.Movimientos).ToListAsync());
        var tags = await Read(db => db.EtiquetasMora.AsNoTracking().ToListAsync());
        var ranges = await Read(db => db.RangosMora.AsNoTracking().ToListAsync());
        var provisions = await Read(db => db.ProvisionesCartera.AsNoTracking().ToListAsync());
        var accruals = await Read(db => db.DevengosInteres.AsNoTracking().ToListAsync());
        var bureau = await Read(db => db.Set<VerificacionBuro>().AsNoTracking().CountAsync());
        if (all.Count != 70 || all.Select(c => c.ClienteId).Distinct().Count() != 68 || bureau != 70) throw new InvalidOperationException("Expedientes incompletos.");
        foreach (var plan in creditPlans)
        {
            var c = all.Single(c => c.Id == ids[plan.Key]);
            if (c.ClienteId != ids[plan.Person] || c.ProductoCreditoId != ids[plan.Product] || c.MontoSolicitado != plan.Amount || c.PlazoMeses != plan.Months || c.Estado.ToString() != plan.FinalState)
                throw new InvalidOperationException("Identidad o estado incorrecto: " + plan.Key);
            if (c.Estado is EstadoCredito.Activo or EstadoCredito.Pagado)
            {
                var scheduled = LoanTable(plan.Amount, plan.Product, plan.Months, plan.DisbursementDate!.Value);
                if (c.Cuotas.Count != scheduled.Count || c.Cuotas.Sum(q => q.Capital) != c.MontoAprobado || c.Cuotas.Any(q => q.Vencimiento != scheduled.Single(s => s.Numero == q.Numero).Vencimiento))
                    throw new InvalidOperationException("Cronograma alterado: " + plan.Key);
                var netCapital = c.Transacciones.Sum(t => t.Tipo == TipoTransaccionCredito.Pago ? t.ACapital : t.Tipo == TipoTransaccionCredito.Reversion ? -t.ACapital : 0m);
                if (netCapital != c.Cuotas.Sum(q => q.CapitalPagado) || c.SaldoCapital != c.MontoAprobado - netCapital)
                    throw new InvalidOperationException("Capital y recibos no concilian: " + plan.Key);
                foreach (var payment in c.Transacciones.Where(t => t.Tipo is TipoTransaccionCredito.Pago or TipoTransaccionCredito.Reversion))
                {
                    if (payment.Monto != payment.ACapital + payment.AInteres + payment.AMora + payment.ACargo) throw new InvalidOperationException("Recibo sin desglose exacto.");
                    if (payment.Fecha < c.FechaDesembolso || payment.Fecha > delivery) throw new InvalidOperationException("Pago fuera de la historia.");
                    if (payment.TurnoId is { } id)
                    {
                        var turn = turns.Single(t => t.Id == id);
                        var description = (payment.Tipo == TipoTransaccionCredito.Reversion ? "Reverso pago " : "Pago ") + c.NumeroCredito;
                        if (turn.OperadorUsuario != payment.UsuarioId || !turn.Movimientos.Any(m => m.Descripcion == description && m.Monto == payment.Monto && m.FechaValor == payment.Fecha))
                            throw new InvalidOperationException("Pago/reverso sin caja del operador.");
                    }
                }
            }
            if (c.Estado == EstadoCredito.Activo)
            {
                var days = c.DiasMora(delivery);
                var expectedBucket = plan.TargetArrears;
                var valid = expectedBucket switch { "Al día" => days == 0, "1–7" => days is >= 1 and <= 7, "8–30" => days is >= 8 and <= 30,
                    "31–60" => days is >= 31 and <= 60, "61–90" => days is >= 61 and <= 90, ">90" => days > 90, _ => false };
                if (!valid) throw new InvalidOperationException($"Mora incorrecta: {plan.Key} {days} días, se esperaba {expectedBucket}.");
                var tag = tags.SingleOrDefault(t => t.CreditoId == c.Id);
                if (days > 0 && (tag is null || tag.DiasMora != days || tag.Fecha != delivery)) throw new InvalidOperationException("Etiqueta de mora ausente o desactualizada.");
                var range = ranges.SingleOrDefault(r => r.Codigo == (tag?.RangoCodigo ?? "A1"));
                var target = Math.Round(c.SaldoCapital * (range?.ProvisionPorcentaje ?? 0m) / 100m, 2, MidpointRounding.AwayFromZero);
                if (c.ProvisionAcumulada != target) throw new InvalidOperationException("Provisión distinta del capital en riesgo por rango.");
            }
            if (c.Estado == EstadoCredito.Pagado && (c.SaldoCapital != 0 || c.Cuotas.Any(q => q.Estado != EstadoCuota.Pagada) || c.Garantes.Any(g => g.Estado == EstadoGarante.Activo)))
                throw new InvalidOperationException("Cancelación incompleta.");
        }
        if (all.Count(c => c.Estado == EstadoCredito.Activo && c.DiasMora(delivery) > 0) != 24 || tags.Count != 24) throw new InvalidOperationException("No hay exactamente 24 créditos atrasados.");
        foreach (var (product, code) in new[] { ("Consumo Familiar", "1.4.02.05.01"), ("Impulso Productivo", "1.4.02.05.02"), ("Mejora de Vivienda", "1.4.02.05.03") })
        {
            var capital = all.Where(c => c.ProductoCreditoId == ids[product] && c.Estado == EstadoCredito.Activo).Sum(c => c.SaldoCapital);
            if (capital != ledger.SelectMany(a => a.Partidas).Where(p => p.CuentaCodigo == code).Sum(p => p.Debe - p.Haber)) throw new InvalidOperationException("Capital sin conciliación por producto.");
        }
        var provisionLedger = ledger.SelectMany(a=>a.Partidas).Where(p=>p.CuentaCodigo=="1.4.99.05.01").Sum(p=>p.Haber-p.Debe);
        if (provisionLedger != all.Sum(c=>c.ProvisionAcumulada) || provisions.Sum(p=>p.Ajuste) != provisionLedger)
            throw new InvalidOperationException("Provisión acumulada sin conciliación con sus asientos.");
        var reversal = all.Single(c => c.Id == ids["C006"]).Transacciones.Single(t => t.Tipo == TipoTransaccionCredito.Reversion);
        if (reversal.SecuenciaReversada is null) throw new InvalidOperationException("Reverso sin vínculo al pago original.");
        if (!all.Single(c => c.Id == ids["C025"]).Cuotas.Any(q => q.Estado == EstadoCuota.Pendiente && q.CapitalPagado + q.InteresPagado > 0)) throw new InvalidOperationException("Falta cuota parcialmente pagada.");
        if (all.Single(c => c.Id == ids["C003"]).Cargos.Single().Estado != EstadoCargoCredito.Pagado || all.Single(c => c.Id == ids["C046"]).Cargos.Single().Estado != EstadoCargoCredito.Pendiente) throw new InvalidOperationException("Cargos pagados/pendientes incorrectos.");
        if (accruals.Count == 0 || provisions.Count == 0) throw new InvalidOperationException("Faltan procesos persistidos.");
        var before = await CurrentFinancialIdentityAsync(); var creditHash = await Read(CreditFingerprintAsync);
        var rejected = await TrySend(new PagarCuota(ids["C049"],10m,bank,"diego.cedeno",Referencia:"TR-REVISION-CANCELADO",Banco:"Banco del Litoral"),"diego.cedeno");
        if (rejected.EsExitoso) throw new InvalidOperationException("Se aceptó un pago sobre crédito cancelado.");
        var month = delivery.AddMonths(-1);
        if (await Send(new EjecutarInteresMensual("diego.cedeno"), "diego.cedeno") != 0
            || await Send(new CalificarMoraDiaria("valeria.rios"), "valeria.rios") != 0
            || await Send(new GenerarProvisionDiaria("diego.cedeno"), "diego.cedeno") != 0
            || await Send(new GenerarDevengoMensual(month.Year, month.Month, "diego.cedeno"), "diego.cedeno") != 0)
            throw new InvalidOperationException("Un proceso volvió a generar operaciones.");
        if (before != await CurrentFinancialIdentityAsync() || creditHash != await Read(CreditFingerprintAsync)) throw new InvalidOperationException("Repetir procesos modificó dinero o créditos.");
        await File.WriteAllTextAsync(Path.Combine(output,"creditos-validados.json"), JsonSerializer.Serialize(new
        {
            Validado = true, Corte = delivery, Expedientes = 70, SociosConCredito = 68, EstadosActuales = all.GroupBy(c => c.Estado.ToString()).ToDictionary(g => g.Key,g => g.Count()),
            CapitalActivo = all.Where(c => c.Estado == EstadoCredito.Activo).Sum(c => c.SaldoCapital), CapitalAprobadoSinDesembolso = all.Where(c => c.Estado == EstadoCredito.Aprobado).Sum(c => c.MontoAprobado),
            HuellaCreditos = creditHash, Cronogramas = all.Count(c => c.Cuotas.Count > 0), EvaluacionesInternas = bureau, PagosEjecutados = all.Sum(c => c.Transacciones.Count(t => t.Tipo == TipoTransaccionCredito.Pago)),
            DistribucionMora = creditPlans.Where(p=>p.FinalState=="Activo").GroupBy(p=>p.TargetArrears).ToDictionary(g=>g.Key,g=>g.Count()),
            Reversos = 1, Atrasados = 24, AlDia = 24, Cancelados = 10, PagosPendientesDeFase6 = false, LibroCajaContabilidadConciliados = true,
            ProvisionAcumulada = all.Sum(c => c.ProvisionAcumulada), Provisiones = provisions.Count, DevengosSinAsientoPropio = accruals.Count, ProcesosRepetibles = true,
            Casos = creditPlans.Select(p => { var c = all.Single(c => c.Id == ids[p.Key]); return new
            { p.Key, p.Person, c.Id, c.NumeroCredito, c.ClienteId, p.Product, p.Amount, p.Months, p.Purpose, EstadoActual = c.Estado.ToString(), EstadoFinalPrevisto = p.FinalState,
                DiasMora = c.DiasMora(delivery), Rango = tags.SingleOrDefault(t => t.CreditoId == c.Id)?.RangoCodigo, c.SaldoCapital, c.ProvisionAcumulada,
                c.FechaSolicitud, c.FechaAprobacion, c.FechaDesembolso, Pagos = c.Transacciones.Count(t => t.Tipo == TipoTransaccionCredito.Pago), TotalPagado = c.Transacciones.Sum(t => t.Tipo == TipoTransaccionCredito.Pago ? t.Monto : t.Tipo == TipoTransaccionCredito.Reversion ? -t.Monto : 0m) }; })
        }, JsonOptions));
    }
}
