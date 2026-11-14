using System.Security.Cryptography;
using System.Text.Json;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Common;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Desktop.Bootstrap;
using SICAFIN.Desktop.Services;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Common;
using SICAFIN.Infrastructure;
using SICAFIN.Infrastructure.Persistence;

internal sealed partial class Phase3
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private static readonly string[] CoreActors = ["valeria.rios", "mariana.ponce", "andres.jaramillo", "diego.cedeno", "paola.velasco"];
    private static readonly string[] CreditActors = ["lucia.santillan", "esteban.alcivar"];
    private sealed class Clock : IFechaOperativa
    {
        public DateOnly Hoy { get; set; }
        public int Hour { get; set; } = 12;
        public DateTime Ahora => Hoy.ToDateTime(new TimeOnly(Hour, 0), DateTimeKind.Local);
    }
    private sealed record Entry(string Key, DateOnly Date, string Action, string Account, decimal Amount = 0,
        string? Other = null, string Actor = "mariana.ponce", bool Bank = false);
    private sealed record Account(string Key, string Person, string Product, string ExpectedState, string Activity = "Normal");
    private sealed record Journal(string Database, string PlanHash, Dictionary<string, Guid> Completed);
    private readonly IServiceProvider services;
    private readonly Clock clock;
    private readonly string path, output, target, journalPath;
    private readonly DateOnly cut;
    private readonly bool includeShares;
    private readonly bool includeLoans;
    private readonly bool includeHistory;
    private readonly DateOnly delivery;
    private int Phase => includeHistory ? 6 : includeLoans ? 5 : includeShares ? 4 : 3;
    private readonly Phase2.Person[] people;
    private readonly Dictionary<string, SesionDto> sessions = [];
    private readonly Dictionary<string, Guid> ids = [];
    private readonly List<Account> accounts = [];
    private readonly List<Entry> events = [];
    private Journal journal = null!;
    private Guid cash, bank;

    private Phase3(IServiceProvider services, Clock clock, string path, string output, string target, DateOnly cut, Phase2.Person[] people, bool includeShares, DateOnly delivery, bool includeLoans, bool includeHistory)
    {
        this.services = services; this.clock = clock; this.path = path; this.output = output;
        this.target = target; this.cut = cut; this.people = people;
        this.includeShares = includeShares; this.delivery = delivery;
        this.includeLoans = includeLoans; this.includeHistory = includeHistory;
        journalPath = Path.Combine(output, $"diario-fase{Phase}-{target}.json");
        if (!includeShares) journalPath = Path.Combine(output, $"diario-{target}.json");
    }
    public static async Task RunAsync(string manifestPath, string rosterPath, string output, string target, bool includeShares = false, bool includeLoans = false, bool includeHistory = false)
    {
        if (target is not ("rehearsal" or "development")) throw new ArgumentException("Destino inválido.");
        if (includeShares && target != "rehearsal") throw new InvalidOperationException("La ampliación histórica se reconstruye y valida en copia antes de incorporarse.");
        using var manifest = JsonDocument.Parse(await File.ReadAllTextAsync(manifestPath)); var root = manifest.RootElement;
        if (root.GetProperty("FaseCompletada").GetInt32() < 2) throw new InvalidOperationException("Falta fase 2.");
        var canonical = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Sicafin", "sicafin.db");
        var scenarioRoot = Path.Combine(Path.GetDirectoryName(canonical)!, "escenarios", "100-socios-v1");
        var path = Path.GetFullPath(root.GetProperty(target == "rehearsal" ? "CopiaEnsayo" : "Destino").GetString()!);
        if (target == "development" && !path.Equals(canonical, StringComparison.OrdinalIgnoreCase)
            || target == "rehearsal" && !path.StartsWith(scenarioRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Destino fuera de Desarrollo.");
        if (!File.Exists(path)) throw new FileNotFoundException("El destino debe existir.", path);
        output = Path.GetFullPath(output); Directory.CreateDirectory(output);
        if (target == "development")
        {
            using var checkedReport = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(output, "fase3-rehearsal.json")));
            if (!checkedReport.RootElement.GetProperty("Validado").GetBoolean()) throw new InvalidOperationException("Falta ensayo validado.");
        }
        var cut = DateOnly.Parse(root.GetProperty("FechaCortePropuesta").GetString()!, System.Globalization.CultureInfo.InvariantCulture);
        // La primera operación financiera congela este corte; no desplaza silenciosamente las altas ya persistidas.
        if (root.GetProperty("RecalcularCorteAntesDePrimeraOperacionFinanciera").GetBoolean()
            && cut != DateOnly.FromDateTime(DateTime.Now) && !File.Exists(Path.Combine(output, $"diario-{target}.json")))
            throw new InvalidOperationException("Revisar el corte del escenario antes de la primera carga financiera.");
        var people = JsonSerializer.Deserialize<Phase2.Person[]>(await File.ReadAllTextAsync(rosterPath))!;
        var clock = new Clock { Hoy = cut };
        using var boot = Bootstrapper.Iniciar(["--environment", "Development", "--Serilog:MinimumLevel:Default", "Warning"],
            rutaDbOverride: path, claveDbOverride: RutaBaseDatos.ClaveCifrado("Development"),
            rutaLogsOverride: Path.Combine(scenarioRoot, "logs", "fase3-" + target), configureServicesOverride: s => s.AddSingleton<IFechaOperativa>(clock));
        var delivery = includeShares ? DateOnly.Parse(root.GetProperty("FechaOperativaEntrega").GetString()!, System.Globalization.CultureInfo.InvariantCulture) : cut;
        var runner = new Phase3(boot.Services, clock, path, output, target, cut, people, includeShares, delivery, includeLoans, includeHistory);
        var credentials = JsonSerializer.Deserialize<Dictionary<string, string>>(await File.ReadAllTextAsync(root.GetProperty("CredencialesLocales").GetString()!))!;
        foreach (var actor in CoreActors.Concat(includeLoans ? CreditActors : Array.Empty<string>()))
        {
            using var scope = boot.Services.CreateScope();
            var login = await scope.ServiceProvider.GetRequiredService<IMediator>().Send(new AutenticarUsuario(actor, credentials[actor]));
            if (!login.EsExitoso) throw new InvalidOperationException("No se pudo iniciar sesión de " + actor);
            runner.sessions[actor] = login.Valor;
        }
        await runner.PrepareAsync();
        await runner.ExecuteAsync();
        await runner.ValidateAsync();
        Console.WriteLine($"Fase {runner.Phase} {target}: libro, caja y asientos conciliados. Validado.");
    }
    private async Task<T> Read<T>(Func<SicafinDbContext, Task<T>> read)
    { using var scope = services.CreateScope(); return await read(scope.ServiceProvider.GetRequiredService<SicafinDbContext>()); }
    private async Task<Resultado<T>> TrySend<T>(IRequest<Resultado<T>> request, string actor)
    {
        using var scope = services.CreateScope(); scope.ServiceProvider.GetRequiredService<SesionActual>().Iniciar(sessions[actor]);
        return await scope.ServiceProvider.GetRequiredService<IMediator>().Send(request);
    }
    private async Task<T> Send<T>(IRequest<Resultado<T>> request, string actor)
    {
        var result = await TrySend(request, actor);
        if (!result.EsExitoso) throw new InvalidOperationException(request.GetType().Name + ": " + string.Join("; ", result.Errores.Select(e => e.Mensaje)));
        return result.Valor;
    }
    private async Task<CuentaAhorro> Get(string key) => await Read(db => db.CuentasAhorro.AsNoTracking().Include(c => c.Movimientos).Include(c => c.Retenciones).SingleAsync(c => c.Id == ids[key]));
    private async Task SaveJournalAsync()
    {
        await File.WriteAllTextAsync(journalPath + ".tmp", JsonSerializer.Serialize(journal, JsonOptions));
        for (var attempt = 0; ; attempt++)
        {
            try { File.Move(journalPath + ".tmp", journalPath, overwrite: true); break; }
            catch (IOException) when (attempt < 5) { await Task.Delay(100 * (attempt + 1)); }
            catch (UnauthorizedAccessException) when (attempt < 5) { await Task.Delay(100 * (attempt + 1)); }
        }
    }
    private async Task PrepareAsync()
    {
        var clients = await Read(db => db.Clientes.AsNoTracking().ToListAsync());
        if (clients.Count != 100 || people.Length != 100 || clients.Any(c => !people.Any(p => p.Documento == c.NumeroDocumento && p.FechaIngreso == c.FechaIngreso)))
            throw new InvalidOperationException("El padrón no corresponde a fase 2.");
        foreach (var person in people) ids[person.Escenario] = clients.Single(c => c.NumeroDocumento == person.Documento).Id;
        var products = await Read(db => db.ProductosAhorro.AsNoTracking().ToListAsync());
        foreach (var product in products) ids[product.Nombre] = product.Id;
        cash = await Read(db => db.MediosPago.Where(m => m.EsEfectivo).Select(m => m.Id).SingleAsync());
        bank = await Read(db => db.MediosPago.Where(m => m.Nombre == "Transferencia").Select(m => m.Id).SingleAsync());
        BuildPlan();
        if (includeShares) await PrepareSharesAsync();
        if (includeLoans) await PrepareLoansAsync();
        if (includeHistory) await PrepareHistoryAsync();
        var planBytes = includeLoans ? JsonSerializer.SerializeToUtf8Bytes(new { cut, accounts, events, creditPlans }) : JsonSerializer.SerializeToUtf8Bytes(new { cut, accounts, events });
        var planHash = Convert.ToHexString(SHA256.HashData(planBytes));
        if (target == "development")
        {
            using var rehearsal = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(output, "fase3-rehearsal.json")));
            if (rehearsal.RootElement.GetProperty("PlanHash").GetString() != planHash) throw new InvalidOperationException("El plan cambió después de validar el ensayo.");
        }
        var resuming = File.Exists(journalPath);
        journal = File.Exists(journalPath) ? JsonSerializer.Deserialize<Journal>(await File.ReadAllTextAsync(journalPath))! : new(path, planHash, []);
        if (journal.Database != path || journal.PlanHash != planHash) throw new InvalidOperationException("El diario pertenece a otro destino o plan; no se mezcla ni se retrocede la historia.");
        var existing = await Read(db => db.CuentasAhorro.AsNoTracking().ToListAsync());
        if (target == "development" && !resuming && (existing.Count != 0 || await Read(db => db.AsientosContables.CountAsync()) != 0
            || await Read(db => db.TurnosCaja.CountAsync()) != 0))
            throw new InvalidOperationException("Desarrollo recibió operaciones desde fase 2; revisar antes de mezclar la historia financiera.");
        foreach (var account in accounts)
        {
            var matching = existing.Where(c => c.ClienteId == ids[account.Person] && c.ProductoAhorroId == ids[account.Product]).ToArray();
            if (matching.Length > 1) throw new InvalidOperationException("Cuenta ambigua: " + account.Key);
            if (matching.Length == 1) ids[account.Key] = matching[0].Id;
        }
        if (existing.Any(c => !accounts.Any(a => ids.GetValueOrDefault(a.Key) == c.Id))) throw new InvalidOperationException("Hay cuentas ajenas al escenario.");
        await File.WriteAllTextAsync(Path.Combine(output, "eventos-planificados.json"), JsonSerializer.Serialize(new { Corte = cut, Cuentas = accounts, Eventos = events.OrderBy(e => e.Date).ThenBy(e => Priority(e.Action)).ThenBy(e => e.Key) }, JsonOptions));
    }
}
