using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Contabilidad;

internal sealed partial class Phase3
{
    private async Task ValidateAsync()
    {
        var all = await Read(db => db.CuentasAhorro.AsNoTracking().AsSplitQuery().Include(c => c.Movimientos).Include(c => c.Retenciones).ToListAsync());
        var ledger = await Read(db => db.AsientosContables.AsNoTracking().Include(a => a.Partidas).ToListAsync());
        var turns = await Read(db => db.TurnosCaja.AsNoTracking().Include(t => t.Movimientos).ToListAsync());
        var clients = await Read(db => db.Clientes.AsNoTracking().ToListAsync());
        if (all.Count != 100 || journal.Completed.Count != events.Count) throw new InvalidOperationException("Carga incompleta.");
        foreach (var spec in accounts)
        {
            var account = all.Single(a => a.Id == ids[spec.Key]);
            if (account.Estado.ToString() != spec.ExpectedState || account.Actividad.ToString() != spec.Activity)
                throw new InvalidOperationException($"Estado/actividad incorrecto: {spec.Key} {account.Estado}/{account.Actividad}.");
            decimal balance = 0;
            foreach (var movement in account.Movimientos.OrderBy(m => m.Fecha).ThenBy(m => m.Id))
            {
                balance += movement.Tipo.EsCredito() ? movement.Monto : -movement.Monto;
                if (balance != movement.SaldoPosterior || movement.FechaValor < account.FechaApertura)
                    throw new InvalidOperationException("Saldo corriente/fecha del libro incoherente: " + spec.Key);
                if (!ledger.Any(a => a.GrupoTransaccionId == movement.OperacionId)) throw new InvalidOperationException("Movimiento sin asiento: " + spec.Key);
                if (movement.TurnoId is { } turnId)
                {
                    var turn = turns.Single(t => t.Id == turnId);
                    if (!turn.Movimientos.Any(m => m.OperacionId == movement.OperacionId && m.Monto == movement.Monto))
                        throw new InvalidOperationException("Movimiento de efectivo sin vínculo a caja: " + spec.Key);
                }
            }
            if (balance != account.Saldo) throw new InvalidOperationException("Saldo del libro no coincide: " + spec.Key);
            var person = clients.Single(c => c.Id == account.ClienteId);
            if (account.FechaSolicitud < person.FechaIngreso || account.FechaAprobacion < account.FechaSolicitud || account.FechaApertura < account.FechaSolicitud)
                throw new InvalidOperationException("Cuenta anterior al ingreso o aprobación.");
        }
        if (ledger.Any(a => a.Estado != EstadoAsiento.Publicado || a.Partidas.Sum(p => p.Debe) != a.Partidas.Sum(p => p.Haber)))
            throw new InvalidOperationException("Asiento sin publicar o desbalanceado.");
        foreach (var turn in turns)
        {
            var net = turn.Movimientos.Sum(m => m.Tipo == TipoMovimientoCaja.Salida ? -m.Monto : m.Monto);
            if (net != turn.SaldoSistema || turn.Estado == EstadoTurno.Cerrado && (turn.SaldoConteo != turn.SaldoSistema || turn.CierreEn < turn.AperturaEn))
                throw new InvalidOperationException("Turno descuadrado.");
            if (turn.Movimientos.Any(m => m.Tipo == TipoMovimientoCaja.Ajuste)) throw new InvalidOperationException("El escenario no utiliza ajustes de caja.");
            if (turn.Estado == EstadoTurno.Abierto && turn.AperturaEn > DateTime.UtcNow) throw new InvalidOperationException("El turno actual no puede abrir en un instante futuro.");
        }
        var openTurns = turns.Where(t => t.Estado == EstadoTurno.Abierto).ToArray();
        if (openTurns.Length != 2) throw new InvalidOperationException("Faltan turnos actuales de las dos ventanillas.");
        var cashLedger = ledger.SelectMany(a => a.Partidas).Where(p => p.CuentaCodigo == "1.1.01.05.01").Sum(p => p.Debe - p.Haber);
        if (cashLedger != openTurns.Sum(t => t.SaldoSistema)) throw new InvalidOperationException("El efectivo contable no coincide con las dos cajas.");
        foreach (var (product, control) in new[] { ("Ahorro Solidario", "2.1.01.35.01"), ("Ahorro Programado", "2.1.01.35.02"), ("DPF Horizonte 90", "2.1.03.15.01"), ("DPF Horizonte 180", "2.1.03.20.01") })
        {
            var savings = all.Where(a => a.ProductoAhorroId == ids[product]).Sum(a => a.Saldo);
            var liability = ledger.SelectMany(a => a.Partidas).Where(p => p.CuentaCodigo == control).Sum(p => p.Haber - p.Debe);
            if (savings != liability) throw new InvalidOperationException("Pasivo del producto no coincide con libretas: " + product);
        }
        var dpf = all.Where(a => a.EsPlazoFijo).ToArray();
        if (dpf.Length != 8 || dpf.Count(a => a.FechaVencimiento > cut) != 5 || dpf.Count(a => a.FechaVencimiento <= cut) != 3)
            throw new InvalidOperationException("Distribución de vencimientos incorrecta.");
        if (await Read(async db => (includeLoans ? 0 : await db.Creditos.CountAsync()) + (includeShares ? 0 : await db.CuentasAporte.CountAsync())) != 0) throw new InvalidOperationException("Operaciones ajenas a esta fase.");
        clock.Hoy = delivery;
        var financialBefore = FinancialIdentity(all, ledger, turns);
        var reportPath = Path.Combine(output, $"fase{Phase}-{target}.json");
        if (File.Exists(reportPath))
        {
            using var previous = JsonDocument.Parse(await File.ReadAllTextAsync(reportPath));
            if (previous.RootElement.GetProperty("HuellaFinanciera").GetString() != financialBefore)
                throw new InvalidOperationException("El checkpoint recibió cambios financieros después de validarse; revisar antes de actualizar su informe.");
        }
        var negativeCases = new List<object>();
        async Task Reject<T>(string name, MediatR.IRequest<SICAFIN.Domain.Common.Resultado<T>> command, string actor, string expected)
        {
            var result = await TrySend(command, actor);
            var message = string.Join("; ", result.Errores.Select(e => e.Mensaje));
            if (result.EsExitoso || !message.Contains(expected, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Rechazo inesperado en " + name + ": " + message);
            negativeCases.Add(new { Caso = name, Rechazado = true, Mensaje = message });
        }
        var currentTurn = openTurns.Single(t => t.OperadorUsuario == "mariana.ponce").Id;
        await Reject("Retiro bloqueado", new RetirarAhorro(ids["V011"], 5m, cash, "mariana.ponce", currentTurn), "mariana.ponce", "bloque");
        await Reject("Depósito bloqueado", new DepositarAhorro(ids["V012"], 5m, cash, "mariana.ponce", currentTurn), "mariana.ponce", "bloque");
        await Reject("Fondos retenidos", new RetirarAhorro(ids["V010"], all.Single(a => a.Id == ids["V010"]).Saldo - 50m, cash, "mariana.ponce", currentTurn), "mariana.ponce", "disponible");
        await Reject("DPF aún vigente", new LiquidarDpf(ids["D001"], cash, currentTurn, "mariana.ponce"), "mariana.ponce", "venc");
        await Reject("Socio pendiente", new SolicitarCuentaAhorro(ids["S083"], ids["Ahorro Solidario"], "mariana.ponce"), "mariana.ponce", "activos");
        await Reject("Usuario de consulta", new DepositarAhorro(ids["V001"], 5m, cash, "paola.velasco", currentTurn), "paola.velasco", "permiso");
        var afterAccounts = await Read(db => db.CuentasAhorro.AsNoTracking().Include(a => a.Movimientos).Include(a => a.Retenciones).ToListAsync());
        var afterLedger = await Read(db => db.AsientosContables.AsNoTracking().Include(a => a.Partidas).ToListAsync());
        var afterTurns = await Read(db => db.TurnosCaja.AsNoTracking().Include(a => a.Movimientos).ToListAsync());
        if (financialBefore != FinancialIdentity(afterAccounts, afterLedger, afterTurns)) throw new InvalidOperationException("Un rechazo cambió datos financieros.");
        if (includeShares) await ValidateSharesAsync();
        if (includeLoans) await ValidateLoansAsync();
        await File.WriteAllTextAsync(reportPath, JsonSerializer.Serialize(new
        {
            Validado = true, Destino = path, Corte = delivery, CortePlanAhorros = cut, PlanHash = journal.PlanHash, Eventos = events.Count, HuellaFinanciera = financialBefore,
            Conteos = new { CuentasAhorro = all.Count, Movimientos = all.Sum(a => a.Movimientos.Count), Asientos = ledger.Count, Turnos = turns.Count, TurnosAbiertos = openTurns.Length },
            Estados = all.GroupBy(a => a.Estado.ToString()).ToDictionary(g => g.Key, g => g.Count()),
            ActividadVista = all.Where(a => !a.EsPlazoFijo && a.Estado == EstadoCuentaAhorro.Activa).GroupBy(a => a.Actividad.ToString()).ToDictionary(g => g.Key, g => g.Count()),
            SaldoAhorros = all.Sum(a => a.Saldo), EfectivoCajas = cashLedger, DpfVigentes = 5, DpfVencidos = 3,
            ConciliacionLibroCajaContabilidad = true, CasosRechazadosSinMutacion = negativeCases,
            Cuentas = accounts.Select(a => { var c = all.Single(c => c.Id == ids[a.Key]); return new { a.Key, a.Person, a.Product, c.Id, c.NumeroCuenta, c.Saldo, c.SaldoDisponible, c.FondosRetenidos, c.Estado, c.Actividad, c.FechaApertura, c.FechaVencimiento }; })
        }, JsonOptions));
    }
    internal static string FinancialIdentity(IReadOnlyList<CuentaAhorro> accounts, IReadOnlyList<AsientoContable> ledger, IReadOnlyList<TurnoCaja> turns)
    {
        var snapshot = new
        {
            Accounts = accounts.OrderBy(a => a.Id).Select(a => new { a.Id, a.Estado, a.Actividad, a.Saldo, a.FondosRetenidos, a.InteresCausado, a.FechaUltimoDevengo, a.FechaUltimoInteres, a.BloqueoDeCreditos, a.BloqueoDeDebitos,
                Movements = a.Movimientos.OrderBy(m => m.Id).Select(m => new { m.Id, m.Tipo, m.Monto, m.FechaValor, m.SaldoPosterior, m.OperacionId }), Retentions = a.Retenciones.OrderBy(r => r.Id).Select(r => new { r.Id, r.Monto, r.FechaLiberacion }) }),
            Ledger = ledger.OrderBy(a => a.Id).Select(a => new { a.Id, a.Estado, a.Fecha, a.Origen, a.OrigenId, a.GrupoTransaccionId, a.Partidas }),
            Turns = turns.OrderBy(t => t.Id).Select(t => new { t.Id, t.Estado, t.SaldoSistema, t.SaldoConteo, t.CierreEn, t.Movimientos })
        };
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(snapshot)));
    }
}
