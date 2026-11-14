using System.Globalization;
using System.Text.Json;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Common;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Desktop.Bootstrap;
using SICAFIN.Desktop.Services;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;
using SICAFIN.Infrastructure;
using SICAFIN.Infrastructure.Persistence;

internal static class Phase2
{
    internal sealed record Person(string Escenario, string Nombres, string Apellidos, string Documento, DateOnly FechaIngreso,
        DateOnly FechaNacimiento, string Celular, string Email, string Ciudad, string Provincia, string Calle, string NumeroCalle,
        string EstadoObjetivo, string EstadoFase2, bool Familiar, bool DireccionAdicional);
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private sealed class Clock : IFechaOperativa
    {
        public DateOnly Hoy { get; set; }
        public DateTime Ahora => Hoy.ToDateTime(new TimeOnly(12, 0), DateTimeKind.Local);
    }
    public static async Task RunAsync(string manifestPath, string rosterPath, string reportDirectory, string target)
    {
        if (target is not ("rehearsal" or "development")) throw new ArgumentException("Destino inválido.");
        using var manifest = JsonDocument.Parse(await File.ReadAllTextAsync(manifestPath)); var root = manifest.RootElement;
        var canonical = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Sicafin", "sicafin.db");
        var scenarioRoot = Path.Combine(Path.GetDirectoryName(canonical)!, "escenarios", "100-socios-v1");
        var path = Path.GetFullPath(root.GetProperty(target == "rehearsal" ? "CopiaEnsayo" : "Destino").GetString()!);
        if (target == "development" && !path.Equals(canonical, StringComparison.OrdinalIgnoreCase)
            || target == "rehearsal" && !path.StartsWith(scenarioRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Destino fuera de Desarrollo.");
        if (!File.Exists(path)) throw new FileNotFoundException("El destino debe existir.", path);
        Directory.CreateDirectory(reportDirectory);
        if (target == "development")
        {
            using var rehearsal = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(reportDirectory, "fase2-rehearsal.json")));
            if (!rehearsal.RootElement.GetProperty("Validado").GetBoolean()) throw new InvalidOperationException("Falta ensayo validado.");
        }
        var people = JsonSerializer.Deserialize<Person[]>(await File.ReadAllTextAsync(rosterPath))!;
        if (people.Length != 100 || people.Select(p => p.Documento).Distinct().Count() != 100 || people.Select(p => p.Nombres + " " + p.Apellidos).Distinct().Count() != 100)
            throw new InvalidOperationException("La cohorte no tiene 100 identidades únicas.");
        foreach (var p in people)
            if (!ValidadorCedula.EsValida(p.Documento) || p.FechaNacimiento.AddYears(18) > p.FechaIngreso)
                throw new InvalidOperationException("Documento o edad inválidos en " + p.Escenario);
        var credentials = JsonSerializer.Deserialize<Dictionary<string, string>>(await File.ReadAllTextAsync(root.GetProperty("CredencialesLocales").GetString()!))!;
        var clock = new Clock { Hoy = people.Min(p => p.FechaIngreso) };
        using var boot = Bootstrapper.Iniciar(["--environment", "Development", "--Serilog:MinimumLevel:Default", "Warning"],
            rutaDbOverride: path, claveDbOverride: RutaBaseDatos.ClaveCifrado("Development"),
            rutaLogsOverride: Path.Combine(scenarioRoot, "logs", "fase2-" + target), configureServicesOverride: s => s.AddSingleton<IFechaOperativa>(clock));
        SesionDto session;
        using (var scope = boot.Services.CreateScope())
        {
            var login = await scope.ServiceProvider.GetRequiredService<IMediator>().Send(new AutenticarUsuario("valeria.rios", credentials["valeria.rios"]));
            if (!login.EsExitoso) throw new InvalidOperationException("No se pudo iniciar sesión de carga.");
            session = login.Valor;
        }
        async Task<T> Read<T>(Func<SicafinDbContext, Task<T>> query)
        { using var s = boot.Services.CreateScope(); return await query(s.ServiceProvider.GetRequiredService<SicafinDbContext>()); }
        async Task<T> Send<T>(IRequest<Resultado<T>> request)
        {
            using var s = boot.Services.CreateScope(); s.ServiceProvider.GetRequiredService<SesionActual>().Iniciar(session);
            var r = await s.ServiceProvider.GetRequiredService<IMediator>().Send(request);
            if (!r.EsExitoso) throw new InvalidOperationException(request.GetType().Name + ": " + string.Join("; ", r.Errores.Select(e => e.Mensaje)));
            return r.Valor;
        }
        var existingDocuments = await Read(db => db.Clientes.Select(c => c.NumeroDocumento).ToListAsync());
        if (existingDocuments.Except(people.Select(p => p.Documento)).Any()) throw new InvalidOperationException("Hay socios ajenos a la cohorte; no se altera ese padrón.");
        var agency = await Read(db => db.Sucursales.SingleAsync(s => s.Codigo == "01"));
        var officer = await Read(db => db.Personal.SingleAsync(p => p.Nombres == "Lucía"));
        var rows = new List<object>();
        foreach (var p in people.OrderBy(p => p.FechaIngreso).ThenBy(p => p.Escenario, StringComparer.Ordinal))
        {
            clock.Hoy = p.FechaIngreso;
            var existing = await Read(db => db.Clientes.AsNoTracking().Include(c => c.Direcciones).Include(c => c.Familiares).SingleOrDefaultAsync(c => c.NumeroDocumento == p.Documento));
            if (existing is not null && (existing.Nombres != p.Nombres || existing.Apellidos != p.Apellidos || existing.FechaIngreso != p.FechaIngreso))
                throw new InvalidOperationException("La identidad existente no coincide con " + p.Escenario);
            var id = existing?.Id ?? await Send(new RegistrarCliente(p.Documento, "Cedula", p.Nombres, p.Apellidos, agency.Id, session.Codigo,
                Calle: p.Calle, NumeroCalle: p.NumeroCalle, Ciudad: p.Ciudad, Provincia: p.Provincia,
                FechaNacimiento: p.FechaNacimiento, Email: p.Email, Celular: p.Celular));
            if (p.DireccionAdicional && (existing is null || !existing.Direcciones.Any(d => d.Tipo == TipoDireccion.Negocio)))
                await Send(new AgregarDireccion(id, "Negocio", p.Ciudad, p.Provincia, session.Codigo, Calle: "Avenida Comercial", Linea1: "Local " + p.NumeroCalle, Pais: "Ecuador"));
            if (p.Familiar && (existing is null || existing.Familiares.Count == 0))
            {
                var reference = people[(Array.IndexOf(people, p) + 17) % people.Length];
                await Send(new AgregarFamiliar(id, reference.Nombres, "ReferenciaPersonal", session.Codigo, Apellidos: reference.Apellidos, Telefono: reference.Celular, Ocupacion: "Comerciante"));
            }
            var current = await Read(db => db.Clientes.AsNoTracking().SingleAsync(c => c.Id == id));
            if (current.OficialId != officer.Id) await Send(new AsignarOficialCliente(id, officer.Id, session.Codigo));
            if (current.Estado == EstadoCliente.Pendiente && p.EstadoFase2 is "Activo" or "Suspendido")
                await Send(new AprobarCliente(id, session.Codigo));
            if (current.Estado == EstadoCliente.Pendiente && p.EstadoFase2 == "Rechazado")
                await Send(new RechazarCliente(id, session.Codigo, "Solicitud no continuada por decisión del solicitante."));
            if (p.EstadoFase2 == "Suspendido" && current.Estado != EstadoCliente.Suspendido)
                await Send(new SuspenderCliente(id, session.Codigo, "Actualización de documentación pendiente."));
            var actual = await Read(db => db.Clientes.AsNoTracking().SingleAsync(c => c.Id == id));
            if (actual.Estado.ToString() != p.EstadoFase2) throw new InvalidOperationException("Estado inesperado: " + p.Escenario);
            rows.Add(new { p.Escenario, Id = id, actual.NumeroCliente, p.Nombres, p.Apellidos, p.Documento, p.FechaIngreso, EstadoActual = actual.Estado.ToString(), EstadoFinalPrevisto = p.EstadoObjetivo });
        }
        var cut = DateOnly.Parse(root.GetProperty("FechaCortePropuesta").GetString()!, CultureInfo.InvariantCulture); clock.Hoy = cut;
        var first = await Send(new ListarClientes(TamanoPagina: 8));
        if (first.Total != 100 || first.TotalPaginas != 13) throw new InvalidOperationException("Paginación no corresponde al padrón completo.");
        var pageIds = new HashSet<Guid>(first.Items.Select(c => c.Id));
        for (var page = 2; page <= first.TotalPaginas; page++)
        {
            var next = await Send(new ListarClientes(Pagina: page, TamanoPagina: 8));
            if (next.Items.Any(c => !pageIds.Add(c.Id))) throw new InvalidOperationException("La paginación repite un socio.");
        }
        if (pageIds.Count != 100) throw new InvalidOperationException("Hay socios inaccesibles mediante paginación.");
        foreach (var sample in people.Where(p => p.Escenario is "S001" or "S020" or "S100"))
        {
            var found = await Send(new ListarClientes(Busqueda: (sample.Nombres + " " + sample.Apellidos).ToUpperInvariant()));
            if (found.Total != 1 || found.Items[0].NumeroDocumento != sample.Documento)
                throw new InvalidOperationException("La búsqueda por nombre completo no recuperó " + sample.Escenario);
        }
        var all = await Read(db => db.Clientes.AsNoTracking().ToListAsync());
        var states = all.GroupBy(c => c.Estado.ToString()).ToDictionary(g => g.Key, g => g.Count());
        var expected = people.GroupBy(p => p.EstadoFase2).ToDictionary(g => g.Key, g => g.Count());
        if (states.Count != expected.Count || states.Any(s => expected.GetValueOrDefault(s.Key) != s.Value)) throw new InvalidOperationException("Distribución de estados incorrecta.");
        var counts = await Read(async db => new { Socios = await db.Clientes.CountAsync(), Direcciones = await db.DireccionesCliente.CountAsync(), Familiares = await db.FamiliaresCliente.CountAsync(), CuentasAhorro = await db.CuentasAhorro.CountAsync(), Creditos = await db.Creditos.CountAsync(), CuentasAporte = await db.CuentasAporte.CountAsync(), Turnos = await db.TurnosCaja.CountAsync(), Asientos = await db.AsientosContables.CountAsync() });
        if (counts.Direcciones != 125 || counts.Familiares != 20) throw new InvalidOperationException("Los domicilios o referencias no coinciden con el manifiesto.");
        if (counts.CuentasAhorro + counts.Creditos + counts.CuentasAporte + counts.Turnos + counts.Asientos != 0) throw new InvalidOperationException("Se encontraron operaciones ajenas a fase 2.");
        await File.WriteAllTextAsync(Path.Combine(reportDirectory, $"fase2-{target}.json"), JsonSerializer.Serialize(new
        {
            Validado = true, Destino = path, Conteos = counts, Estados = states, Paginas = first.TotalPaginas, Personas = rows,
            AltasUltimos90Dias = all.Count(c => c.FechaIngreso >= cut.AddDays(-89) && c.FechaIngreso <= cut),
            PendientesDeTransicionFinal = people.Where(p => p.EstadoFase2 != p.EstadoObjetivo).Select(p => p.Escenario), FechaCorte = cut
        }, JsonOptions));
        Console.WriteLine($"Fase 2 {target}: 100 socios, 13 páginas, sin operaciones financieras. Validado.");
    }
}
