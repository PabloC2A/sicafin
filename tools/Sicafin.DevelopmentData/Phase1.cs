using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using MediatR;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Common;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Desktop.Bootstrap;
using SICAFIN.Desktop.Services;
using SICAFIN.Domain.Common;
using SICAFIN.Infrastructure;
using SICAFIN.Infrastructure.Persistence;

internal sealed partial class Phase1
{
    private readonly IServiceProvider services;
    private readonly DateOnly start;
    private readonly DateOnly cut;
    private readonly Dictionary<string, string> credentials;
    private SesionDto session = null!;
    private const string Actor = "valeria.rios";
    private Phase1(IServiceProvider services, DateOnly start, DateOnly cut, Dictionary<string, string> credentials)
    { this.services = services; this.start = start; this.cut = cut; this.credentials = credentials; }

    public static async Task RunAsync(string manifestPath, string reportDirectory, string target)
    {
        if (target is not ("rehearsal" or "development")) throw new ArgumentException("Destino permitido: rehearsal o development.");
        using var manifest = JsonDocument.Parse(await File.ReadAllTextAsync(manifestPath));
        var root = manifest.RootElement;
        var canonical = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Sicafin", "sicafin.db");
        var destination = Path.GetFullPath(root.GetProperty(target == "rehearsal" ? "CopiaEnsayo" : "Destino").GetString()!);
        var scenarioRoot = Path.Combine(Path.GetDirectoryName(canonical)!, "escenarios", "100-socios-v1");
        if (target == "development" && !destination.Equals(canonical, StringComparison.OrdinalIgnoreCase)
            || target == "rehearsal" && !destination.StartsWith(scenarioRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("La ruta no pertenece a los destinos de Desarrollo autorizados.");
        if (!File.Exists(destination)) throw new FileNotFoundException("El destino debe existir; no se crea una base accidental.", destination);
        Directory.CreateDirectory(reportDirectory);
        var rehearsalReport = Path.Combine(reportDirectory, "fase1-rehearsal.json");
        if (target == "development")
        {
            using var previous = JsonDocument.Parse(await File.ReadAllTextAsync(rehearsalReport));
            if (!previous.RootElement.GetProperty("Validado").GetBoolean()) throw new InvalidOperationException("Falta ensayo aprobado.");
        }
        var start = DateOnly.Parse(root.GetProperty("InicioHistoriaPropuesto").GetString()!, CultureInfo.InvariantCulture);
        var cut = DateOnly.Parse(root.GetProperty("FechaCortePropuesta").GetString()!, CultureInfo.InvariantCulture);
        var credentialPath = Path.Combine(scenarioRoot, "credenciales-locales.json");
        Directory.CreateDirectory(scenarioRoot);
        var credentials = File.Exists(credentialPath)
            ? JsonSerializer.Deserialize<Dictionary<string, string>>(await File.ReadAllTextAsync(credentialPath))!
            : new Dictionary<string, string>();
        foreach (var code in Staff.Select(s => s.Code).Prepend("admin"))
            if (!credentials.ContainsKey(code)) credentials[code] = Convert.ToHexString(RandomNumberGenerator.GetBytes(10)) + "aA7!";
        await File.WriteAllTextAsync(credentialPath, JsonSerializer.Serialize(credentials, JsonOptions));
        var key = RutaBaseDatos.ClaveCifrado("Development");
        await GuardBeforeWriteAsync(destination, key);
        using var boot = Bootstrapper.Iniciar(["--environment", "Development", "--Serilog:MinimumLevel:Default", "Warning"],
            rutaDbOverride: destination, claveDbOverride: key, claveAdminOverride: credentials["admin"],
            rutaLogsOverride: Path.Combine(scenarioRoot, "logs", target),
            configureServicesOverride: s => s.AddSingleton<IFechaOperativa>(new Clock(start)));
        var phase = new Phase1(boot.Services, start, cut, credentials);
        await phase.LoginAsync("admin");
        await phase.PrepareUsersAsync();
        await phase.LoginAsync(Actor);
        await phase.PrepareInstitutionAsync();
        await phase.PrepareAccountsAsync();
        await phase.PrepareCatalogsAsync();
        await phase.PrepareProductsAsync();
        var report = await phase.ValidateAsync(destination, credentialPath);
        var path = Path.Combine(reportDirectory, $"fase1-{target}.json");
        await File.WriteAllTextAsync(path, JsonSerializer.Serialize(report, JsonOptions));
        Console.WriteLine(JsonSerializer.Serialize(new { Destino = target, Informe = Path.GetFullPath(path), CredencialesLocales = credentialPath, Validado = true }));
    }

    private static async Task GuardBeforeWriteAsync(string path, string key)
    {
        await using var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Password = key, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ConnectionString);
        await db.OpenAsync(); using var command = db.CreateCommand();
        command.CommandText = "SELECT (SELECT COUNT(*) FROM Clientes)+(SELECT COUNT(*) FROM Creditos)+(SELECT COUNT(*) FROM CuentasAhorro)+(SELECT COUNT(*) FROM CuentasAporte)+(SELECT COUNT(*) FROM TurnosCaja)+(SELECT COUNT(*) FROM AsientosContables)";
        if (Convert.ToInt64(await command.ExecuteScalarAsync(), CultureInfo.InvariantCulture) != 0)
            throw new InvalidOperationException("El destino ya tiene operaciones o socios: no se aplica una preparación de fase 1 sobre datos ajenos.");
    }

    private async Task LoginAsync(string code)
    {
        using var scope = services.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<IMediator>().Send(new AutenticarUsuario(code, credentials[code]));
        if (!result.EsExitoso) throw new InvalidOperationException($"No se pudo ingresar como {code}: " + string.Join("; ", result.Errores.Select(e => e.Mensaje)));
        session = result.Valor;
        scope.ServiceProvider.GetRequiredService<SesionActual>().Iniciar(session);
    }
    private async Task<Resultado<T>> SendAsync<T>(IRequest<Resultado<T>> request)
    {
        using var scope = services.CreateScope(); scope.ServiceProvider.GetRequiredService<SesionActual>().Iniciar(session);
        return await scope.ServiceProvider.GetRequiredService<IMediator>().Send(request);
    }
    private async Task<T> DoAsync<T>(IRequest<Resultado<T>> request)
    {
        var result = await SendAsync(request);
        if (!result.EsExitoso) throw new InvalidOperationException(request.GetType().Name + ": " + string.Join("; ", result.Errores.Select(e => e.Mensaje)));
        return result.Valor;
    }
    private async Task<T> ReadAsync<T>(Func<SicafinDbContext, Task<T>> query)
    { using var scope = services.CreateScope(); return await query(scope.ServiceProvider.GetRequiredService<SicafinDbContext>()); }
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private sealed class Clock(DateOnly day) : IFechaOperativa
    {
        public DateOnly Hoy => day;
        public DateTime Ahora => day.ToDateTime(new TimeOnly(12, 0), DateTimeKind.Local);
    }
}
