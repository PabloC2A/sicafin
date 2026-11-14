using Microsoft.EntityFrameworkCore;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Caja;

internal sealed partial class Phase3
{
    private async Task ExecuteAsync()
    {
        foreach (var group in events.OrderBy(e => e.Date).ThenBy(e => Priority(e.Action)).ThenBy(e => e.Key, StringComparer.Ordinal).GroupBy(e => e.Date))
        {
            clock.Hoy = group.Key; clock.Hour = 12;
            foreach (var entry in group)
            {
                if (journal.Completed.ContainsKey(entry.Key)) continue;
                try { journal.Completed[entry.Key] = await ExecuteEntryAsync(entry); }
                catch (Exception ex) { throw new InvalidOperationException($"Evento {entry.Key} ({entry.Date}): {ex.Message}", ex); }
                await SaveJournalAsync();
            }
            if ((group.Key != cut || includeShares) && !(includeHistory && group.Key == delivery)) await CloseTurnsAsync(group.Key);
        }
        clock.Hoy = delivery; clock.Hour = 12;
        // Dos turnos operables al corte, con el efectivo arrastrado del cierre previo.
        await EnsureTurnAsync("mariana.ponce"); await EnsureTurnAsync("andres.jaramillo");
    }
    private async Task<Guid> ExecuteEntryAsync(Entry entry)
    {
        if (includeHistory && (entry.Action.StartsWith("History", StringComparison.Ordinal) || entry.Action is "LoanPay" or "LoanReverse" or "LoanRepay" or "LoanFee")) return await ExecuteHistoryAsync(entry);
        if (entry.Action.StartsWith("Loan", StringComparison.Ordinal)) return await ExecuteLoanAsync(entry);
        if (entry.Action.StartsWith("Apo", StringComparison.Ordinal)) return await ExecuteShareAsync(entry);
        var spec = accounts.Single(a => a.Key == entry.Account);
        if (entry.Action is "Request" or "Dpf" && ids.TryGetValue(entry.Account, out var existing)) return existing;
        var id = ids.GetValueOrDefault(entry.Account);
        CuentaAhorro? account = id == Guid.Empty ? null : await Get(entry.Account);
        async Task<Guid?> Turn() => entry.Bank ? null : await EnsureTurnAsync(entry.Actor);
        var method = entry.Bank ? bank : cash;
        var reference = entry.Bank ? $"TR-{entry.Date:yyyyMMdd}-{entry.Account}" : null;
        var bankName = entry.Bank ? "Banco del Litoral" : null;
        bool Movement(TipoMovimientoAhorro type) => account!.Movimientos.Any(m => m.Tipo == type && m.FechaValor == entry.Date && m.Monto == entry.Amount);
        Guid result;
        switch (entry.Action)
        {
            case "Request":
                result = await Send(new SolicitarCuentaAhorro(ids[spec.Person], ids[spec.Product], entry.Actor), entry.Actor);
                ids[entry.Account] = result; return result;
            case "Approve":
                if (account!.Estado != EstadoCuentaAhorro.PendienteAprobacion) return id;
                return await Send(new AprobarCuentaAhorro(id, entry.Actor), entry.Actor);
            case "Activate":
                if (account!.Estado != EstadoCuentaAhorro.Aprobada) return id;
                return await Send(new ActivarCuentaAhorro(id, entry.Actor, entry.Amount > 0 ? entry.Amount : null,
                    entry.Amount > 0 ? method : null, entry.Amount > 0 ? await Turn() : null), entry.Actor);
            case "Dpf":
                var months = spec.Product.EndsWith("180", StringComparison.Ordinal) ? 6 : 3;
                result = await Send(new ConstituirDpf(ids[spec.Person], ids[spec.Product], entry.Amount, months * 30, method, await Turn(), entry.Actor), entry.Actor);
                ids[entry.Account] = result; return result;
            case "Deposit":
                if (Movement(TipoMovimientoAhorro.Deposito)) return id;
                return await Send(new DepositarAhorro(id, entry.Amount, method, entry.Actor, await Turn(), reference, bankName), entry.Actor);
            case "Withdraw":
                if (Movement(TipoMovimientoAhorro.Retiro)) return id;
                return await Send(new RetirarAhorro(id, entry.Amount, method, entry.Actor, await Turn(), reference, bankName), entry.Actor);
            case "Transfer":
                var existingTransfer = account!.Movimientos.SingleOrDefault(m => m.Tipo == TipoMovimientoAhorro.TransferenciaSalida && m.Descripcion!.Contains(entry.Key, StringComparison.Ordinal));
                return existingTransfer?.OperacionId ?? await Send(new TransferirEntreCuentasAhorro(id, ids[entry.Other!], entry.Amount, entry.Actor, entry.Key), entry.Actor);
            case "Charge":
                if (Movement(TipoMovimientoAhorro.Cargo)) return id;
                return await Send(new AplicarCargoAhorro(id, entry.Amount, entry.Actor, "Reposición de libreta"), entry.Actor);
            case "Interest":
                if (account!.FechaUltimoInteres >= entry.Date) return id;
                return await Send(new CapitalizarInteres(id, entry.Actor), entry.Actor);
            case "Hold":
                var hold = account!.Retenciones.SingleOrDefault(r => r.Motivo == entry.Key);
                return hold?.Id ?? await Send(new RetenerFondosCuentaAhorro(id, entry.Amount, entry.Key, entry.Actor), entry.Actor);
            case "Release":
                var retained = account!.Retenciones.Single(r => r.Motivo == entry.Other);
                if (!retained.EstaVigente) return retained.Id;
                return await Send(new LiberarFondosCuentaAhorro(id, retained.Id, entry.Actor), entry.Actor);
            case "Block":
                if (entry.Other == "Debitos" ? account!.BloqueoDeDebitos : account!.BloqueoDeCreditos) return id;
                return await Send(new BloquearCuentaAhorro(id, entry.Other!, "Verificación de documentación solicitada por el socio", entry.Actor), entry.Actor);
            case "Close":
                if (account!.Estado == EstadoCuentaAhorro.Cerrada) return id;
                return await Send(new CerrarCuentaAhorro(id, entry.Actor, true, method, await Turn()), entry.Actor);
            case "Reject":
                if (account!.Estado == EstadoCuentaAhorro.Rechazada) return id;
                return await Send(new RechazarCuentaAhorro(id, entry.Actor, "El solicitante decidió no continuar con las condiciones propuestas."), entry.Actor);
            case "WithdrawRequest":
                if (account!.Estado == EstadoCuentaAhorro.Desistida) return id;
                return await Send(new RetirarSolicitudCuentaAhorro(id, entry.Actor, "El socio pospuso su meta de ahorro."), entry.Actor);
            case "Activity":
                var activity = await Send(new ActualizarActividadDeCuentasAhorro(entry.Actor), entry.Actor);
                Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(activity)); return id;
            default: throw new InvalidOperationException("Evento no soportado: " + entry.Action);
        }
    }
    private async Task<Guid> EnsureTurnAsync(string actor)
    {
        var cashier = await Read(db => db.Personal.AsNoTracking().SingleAsync(p => p.UsuarioId == sessions[actor].UsuarioId));
        var box = await Read(db => db.Cajas.AsNoTracking().SingleAsync(c => c.Nombre == (actor == "andres.jaramillo" ? "Ventanilla Atención" : "Ventanilla Principal")));
        var prior = await Read(db => db.TurnosCaja.AsNoTracking().Where(t => t.CajaId == box.Id).OrderByDescending(t => t.AperturaEn).FirstOrDefaultAsync());
        if (prior is { Estado: EstadoTurno.Abierto })
        {
            if (DateOnly.FromDateTime(prior.AperturaEn.ToLocalTime()) != clock.Hoy || prior.OperadorUsuario != actor) throw new InvalidOperationException("Hay un turno abierto ajeno a la fecha/operador del evento.");
            return prior.Id;
        }
        if (prior is not null && DateOnly.FromDateTime(prior.AperturaEn.ToLocalTime()) >= clock.Hoy)
            throw new InvalidOperationException("No se vuelve atrás ni se reabre un turno histórico.");
        var hour = clock.Hour;
        clock.Hour = includeShares && clock.Hoy == DateOnly.FromDateTime(DateTime.Now) ? Math.Min(9, DateTime.Now.Hour) : 9;
        var id = await Send(new AbrirTurno(box.Id, cashier.Id, prior?.SaldoSistema ?? 0m, actor), actor);
        clock.Hour = hour; return id;
    }
    private async Task CloseTurnsAsync(DateOnly date)
    {
        var turns = await Read(db => db.TurnosCaja.AsNoTracking().Where(t => t.Estado == EstadoTurno.Abierto).ToListAsync());
        foreach (var turn in turns)
        {
            var opening = DateOnly.FromDateTime(turn.AperturaEn.ToLocalTime());
            if (opening > date) continue; // Reanudación: los días ya completados no tocan un turno posterior.
            if (opening < date) throw new InvalidOperationException("Turno abierto de otro día.");
            clock.Hour = 18; await Send(new CerrarTurno(turn.Id, turn.SaldoSistema, turn.OperadorUsuario), turn.OperadorUsuario);
        }
        clock.Hour = 12;
    }
}
