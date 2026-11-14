using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SICAFIN.Application.Aportes.Comandos;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Application.Contabilidad.Dtos;
using SICAFIN.Domain.Aportes;
using SICAFIN.Domain.Contabilidad;

internal sealed partial class Phase3
{
    private const decimal Surplus = 4200.17m;
    private const string OpeningBank = "1.1.03.05.03", OpeningSurplus = "3.6.01.05.03";
    private async Task PrepareSharesAsync()
    {
        foreach (var (code, name) in new[] { (OpeningBank, "Banco de excedentes del ejercicio anterior"), (OpeningSurplus, "Excedentes aprobados del ejercicio anterior") })
            if (!await Read(db => db.CuentasContables.AnyAsync(c => c.Codigo == code)))
                await Send(new CrearCuentaContable(code, name, true, "diego.cedeno", PermiteAsientoManual: true), "diego.cedeno");
        var mapping = await Read(db => db.MapeosActividadFinanciera.SingleAsync(m => m.Actividad == ActividadFinanciera.ExcedentesPorDistribuir));
        if (mapping.CuentaCodigo != OpeningSurplus) await Send(new ActualizarMapeoActividadFinanciera(mapping.Id, OpeningSurplus, "diego.cedeno"), "diego.cedeno");
        if (await Read(db => db.AsientosContables.AnyAsync(a => a.Detalle == "Saldo inicial aprobado de excedentes 2025"))) await LockOpeningAccountsAsync();
        ids["ProductoAporte"] = await Read(db => db.ProductosAporte.Select(p => p.Id).SingleAsync());
        for (var i = 1; i <= 60; i++)
        {
            var key = $"A{i:000}"; var person = people.Single(p => p.Escenario == $"S{i:000}");
            var date = i <= 56 ? cut.AddMonths(-18).AddDays(110) : cut.AddDays(-40);
            if (date < person.FechaIngreso.AddDays(2)) date = person.FechaIngreso.AddDays(2);
            if (date > cut.AddDays(-32)) throw new InvalidOperationException("No cabe la historia de liquidación después del alta.");
            events.Add(new(key + "-apertura", date, "ApoOpen", key));
            events.Add(new(key + "-compra", date.AddDays(1), "ApoBuy", key, i == 1 ? 104 : 3 + i * 7 % 25));
            if (i <= 56 && i % 3 == 0) events.Add(new(key + "-compra-adicional", date.AddDays(20), "ApoBuy", key, 5, Bank: true));
            if (i >= 57) events.Add(new(key + "-liquidacion", cut.AddDays(-32), "ApoClose", key));
            if (i <= 30) events.Add(new(key + "-pago-ahorro", cut.AddDays(-18), "ApoPaySavings", key, Other: $"V{i:000}", Actor: "diego.cedeno"));
            else if (i <= 42) events.Add(new(key + "-pago-caja", cut.AddDays(-29), "ApoPayCash", key, Actor: "diego.cedeno"));
        }
        events.Add(new("saldo-inicial-excedentes", new DateOnly(cut.Year - 1, 12, 31), "ApoSeed", "A001", Actor: "diego.cedeno"));
        events.Add(new("declaracion-asamblea", cut.AddDays(-230), "ApoDeclare", "A001", Actor: "diego.cedeno"));
        var existing = await Read(db => db.CuentasAporte.AsNoTracking().ToListAsync());
        foreach (var account in existing)
        {
            var person = people.SingleOrDefault(p => ids[p.Escenario] == account.ClienteId);
            if (person is null || int.Parse(person.Escenario.AsSpan(1), System.Globalization.CultureInfo.InvariantCulture) > 60)
                throw new InvalidOperationException("Cuenta de aportes ajena al escenario.");
            var key = "A" + person.Escenario[1..];
            if (ids.ContainsKey(key)) throw new InvalidOperationException("Aporte ambiguo: " + key);
            ids[key] = account.Id;
        }
    }
    private async Task<CuentaAporte> Share(string key) => await Read(db => db.CuentasAporte.AsNoTracking().Include(a => a.Movimientos).SingleAsync(a => a.Id == ids[key]));
    private async Task<Guid> ExecuteShareAsync(Entry entry)
    {
        if (entry.Action == "ApoOpen")
        {
            if (ids.TryGetValue(entry.Account, out var existing)) return existing;
            var id = await Send(new AbrirCuentaAporte(ids["S" + entry.Account[1..]], ids["ProductoAporte"], entry.Actor), entry.Actor);
            ids[entry.Account] = id; return id;
        }
        var account = await Share(entry.Account);
        switch (entry.Action)
        {
            case "ApoBuy":
                if (account.Movimientos.Any(m => m.Tipo == TipoMovimientoAporte.Compra && m.FechaValor == entry.Date && m.Certificados == entry.Amount)) return account.Id;
                return await Send(new ComprarCertificados(account.Id, (int)entry.Amount, entry.Bank ? bank : cash, entry.Actor,
                    entry.Bank ? null : await EnsureTurnAsync(entry.Actor), entry.Bank ? "AP-" + entry.Account : null, entry.Bank ? "Banco del Litoral" : null), entry.Actor);
            case "ApoClose":
                if (!account.EstaActiva) return account.Id;
                return await Send(new CerrarCuentaAporte(account.Id, cash, entry.Actor, await EnsureTurnAsync(entry.Actor)), entry.Actor);
            case "ApoSeed":
                if (!await Read(db => db.AsientosContables.AnyAsync(a => a.Detalle == "Saldo inicial aprobado de excedentes 2025")))
                    await Send(new RegistrarAsientoManual("Diario", entry.Date, "Saldo inicial aprobado de excedentes 2025", "Caja de Ahorro Valle del Río", entry.Actor,
                        [new PartidaDto(OpeningBank, Surplus, 0), new PartidaDto(OpeningSurplus, 0, Surplus)]), entry.Actor);
                await LockOpeningAccountsAsync();
                return account.Id;
            case "ApoDeclare":
                if (account.Movimientos.Any(m => m.Tipo == TipoMovimientoAporte.Dividendo && m.Ejercicio == cut.Year - 1)) return account.Id;
                var count = await Send(new DistribuirExcedentes(cut.Year - 1, Surplus, entry.Actor), entry.Actor);
                if (count != 56) throw new InvalidOperationException("La asamblea no abarca las 56 cuentas previstas.");
                return account.Id;
            case "ApoPaySavings":
                if (account.ExcedentePorPagar == 0 && account.Movimientos.Any(m => m.Tipo == TipoMovimientoAporte.PagoDividendo)) return account.Id;
                await Send(new PagarDividendoACuentaAhorro(account.Id, ids[entry.Other!], entry.Actor), entry.Actor); return account.Id;
            case "ApoPayCash":
                if (account.ExcedentePorPagar == 0 && account.Movimientos.Any(m => m.Tipo == TipoMovimientoAporte.PagoDividendo)) return account.Id;
                await Send(new PagarDividendo(account.Id, cash, entry.Actor, await EnsureTurnAsync(entry.Actor)), entry.Actor); return account.Id;
            default: throw new InvalidOperationException("Evento de aporte no soportado.");
        }
    }
    private async Task LockOpeningAccountsAsync()
    {
        foreach (var code in new[] { OpeningBank, OpeningSurplus })
            if (await Read(db => db.CuentasContables.AnyAsync(c => c.Codigo == code && c.PermiteAsientoManual)))
                await Send(new ActualizarCuentaContable(code, "diego.cedeno", PermiteAsientoManual: false), "diego.cedeno");
    }
    private async Task ValidateSharesAsync()
    {
        var shares = await Read(db => db.CuentasAporte.AsNoTracking().Include(a => a.Movimientos).ToListAsync());
        var entries = await Read(db => db.AsientosContables.AsNoTracking().Include(a => a.Partidas).ToListAsync());
        if (shares.Count != 60 || shares.Count(a => a.EstaActiva) != 56 || shares.Count(a => a.ExcedentePorPagar > 0) != 14
            || shares.Count(a => a.EstaActiva && a.ExcedentePorPagar == 0) != 42) throw new InvalidOperationException("Distribución de aportes incorrecta.");
        foreach (var share in shares)
        {
            var certificates = share.Movimientos.Sum(m => m.Tipo == TipoMovimientoAporte.Compra ? m.Certificados : m.Tipo == TipoMovimientoAporte.Devolucion ? -m.Certificados : 0);
            var dividend = share.Movimientos.Sum(m => m.Tipo == TipoMovimientoAporte.Dividendo ? m.Total : m.Tipo == TipoMovimientoAporte.PagoDividendo ? -m.Total : 0m);
            if (certificates != share.Certificados || dividend != share.ExcedentePorPagar || share.Movimientos.Any(m => m.FechaValor < share.FechaApertura)) throw new InvalidOperationException("Libro de aportes no concilia.");
        }
        decimal Ledger(string account) => entries.SelectMany(e => e.Partidas).Where(p => p.CuentaCodigo == account).Sum(p => p.Haber - p.Debe);
        if (Ledger("3.1.03.05.01") != shares.Sum(a => a.Total) || Ledger("2.5.90.90.30") != shares.Sum(a => a.ExcedentePorPagar)
            || Ledger(OpeningSurplus) != 0 || -Ledger(OpeningBank) != Surplus) throw new InvalidOperationException("Capital, dividendos o saldo inicial no concilian.");
        if (shares.SelectMany(a => a.Movimientos).Where(m => m.Tipo == TipoMovimientoAporte.Dividendo).Sum(m => m.Total) != Surplus) throw new InvalidOperationException("Se perdieron centavos en el reparto.");
        var eligible = shares.Where(a => a.EstaActiva).ToArray(); var totalCertificates = eligible.Sum(a => a.Certificados);
        var allocation = eligible.ToDictionary(a => a.Id, a => decimal.Truncate(a.Certificados * (Surplus * 100m) / totalCertificates) / 100m);
        allocation[ids["A001"]] += Surplus - allocation.Values.Sum();
        foreach (var share in eligible)
            if (share.Movimientos.Single(m => m.Tipo == TipoMovimientoAporte.Dividendo).Total != allocation[share.Id]) throw new InvalidOperationException("Prorrateo incorrecto en " + share.NumeroCuenta);
        var before = ShareFingerprint(shares);
        var financialBefore = await CurrentFinancialIdentityAsync();
        async Task Rejected<T>(MediatR.IRequest<SICAFIN.Domain.Common.Resultado<T>> command, string actor)
        { if ((await TrySend(command, actor)).EsExitoso) throw new InvalidOperationException("Debía rechazar " + command.GetType().Name); }
        await Rejected(new DistribuirExcedentes(cut.Year - 1, Surplus, "diego.cedeno"), "diego.cedeno");
        await Rejected(new PagarDividendoACuentaAhorro(ids["A001"], ids["V001"], "diego.cedeno"), "diego.cedeno");
        await Rejected(new PagarDividendoACuentaAhorro(ids["A043"], ids["V001"], "diego.cedeno"), "diego.cedeno");
        await Rejected(new ComprarCertificados(ids["A057"], 1, bank, "mariana.ponce", Referencia: "AP-REVISION", Banco: "Banco del Litoral"), "mariana.ponce");
        await Rejected(new PagarDividendoACuentaAhorro(ids["A043"], ids["V043"], "paola.velasco"), "paola.velasco");
        var after = await Read(db => db.CuentasAporte.AsNoTracking().Include(a => a.Movimientos).ToListAsync());
        if (before != ShareFingerprint(after)) throw new InvalidOperationException("Un rechazo modificó los aportes.");
        if (financialBefore != await CurrentFinancialIdentityAsync()) throw new InvalidOperationException("Un rechazo modificó ahorro, caja o contabilidad.");
        await File.WriteAllTextAsync(Path.Combine(output, "aportes-validados.json"), JsonSerializer.Serialize(new
        {
            Validado = true, Corte = delivery, Cuentas = 60, Activas = 56, Cerradas = 4, Pagadas = 42, Pendientes = 14, PagosAAhorro = 30, PagosPorCaja = 12,
            Ejercicio = cut.Year - 1, ExcedenteDeclarado = Surplus, ExcedentePendiente = shares.Sum(a => a.ExcedentePorPagar), CapitalSocial = shares.Sum(a => a.Total),
            HuellaAportes = before, LibroYContabilidadConciliados = true,
            Personas = Enumerable.Range(1, 60).Select(i => { var a = shares.Single(a => a.Id == ids[$"A{i:000}"]); return new { Escenario = $"S{i:000}", a.Id, a.NumeroCuenta, a.ClienteId, a.Estado, a.Certificados, a.Total, a.ExcedentePorPagar }; })
        }, JsonOptions));
    }
    private async Task<string> CurrentFinancialIdentityAsync() => FinancialIdentity(
        await Read(db => db.CuentasAhorro.AsNoTracking().AsSplitQuery().Include(a => a.Movimientos).Include(a => a.Retenciones).ToListAsync()),
        await Read(db => db.AsientosContables.AsNoTracking().Include(a => a.Partidas).ToListAsync()),
        await Read(db => db.TurnosCaja.AsNoTracking().Include(a => a.Movimientos).ToListAsync()));
    internal static string ShareFingerprint(IReadOnlyList<CuentaAporte> shares) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(
        shares.OrderBy(a => a.Id).Select(a => new { a.Id, a.ClienteId, a.Estado, a.FechaApertura, a.ValorNominal, a.Certificados, a.ExcedentePorPagar, a.Movimientos }))));
}
