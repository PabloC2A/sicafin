using ClosedXML.Excel;
using Microsoft.Data.Sqlite;
using UglyToad.PdfPig;
using System.Globalization;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Consultas;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Application.Reporting;
using SICAFIN.Application.Respaldo;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Desktop.Bootstrap;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Seguridad;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Personal;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Tests.Desktop;

/// <summary>
/// Integración de journeys (parte 22): reportes con datos reales y respaldo del libro.
/// </summary>
[Collection("BootstrapLifecycle")]
public sealed class E2EJourneys22Tests : E2EJourneyTest
{
    private sealed class FechaPrueba : IFechaOperativa
    {
        public DateOnly Hoy => new(2026, 10, 3);
        public DateTime Ahora => new(2026, 10, 3, 12, 0, 0);
    }

    private const string ClaveAdmin = "E2E-admin-local-2026";

    private sealed class Mundo(BootstrapResult boot)
    {
        public BootstrapResult Boot { get; } = boot;
        public SesionDto Sesion { get; set; } = null!;
        public string Usuario => Sesion.Codigo;
    }

    private BootstrapResult Arrancar(string nombre)
    {
        var dir = Path.Combine(Path.GetTempPath(), $"sicafin-e2e22-{nombre}-" + Guid.NewGuid().ToString("N"));
        return Own(Bootstrapper.Iniciar(["--environment", "Development"],
            rutaDbOverride: Path.Combine(dir, "e2e.db"),
            claveDbOverride: $"E2E22-{nombre}-local",
            claveAdminOverride: ClaveAdmin,
            rutaLogsOverride: dir,
            configureServicesOverride: s => s.AddSingleton<IFechaOperativa, FechaPrueba>()), dir);
    }

    private async Task<Mundo> MundoLogueadoAsync(string nombre)
    {
        var mundo = new Mundo(Arrancar(nombre));
        using (var login = mundo.Boot.Services.CreateScope())
        {
            var mediador = login.ServiceProvider.GetRequiredService<IMediator>();
            var sesion = login.ServiceProvider.GetRequiredService<SesionActual>();
            var vm = new LoginViewModel(mediador, sesion) { CodigoCajero = "admin", Password = ClaveAdmin };
            SesionDto? dto = null;
            vm.LoginSucceeded += d => dto = d;
            await vm.LoginCommand.ExecuteAsync(null);
            Assert.NotNull(dto);
            mundo.Sesion = dto!;
        }
        return mundo;
    }

    private static async Task<Resultado<T>> Send<T>(Mundo mundo, IRequest<Resultado<T>> mensaje)
    {
        using var scope = mundo.Boot.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<SesionActual>().Iniciar(mundo.Sesion);
        return await scope.ServiceProvider.GetRequiredService<IMediator>().Send(mensaje);
    }

    private static async Task<T> Db<T>(Mundo mundo, Func<SicafinDbContext, Task<T>> leer)
    {
        using var scope = mundo.Boot.Services.CreateScope();
        return await leer(scope.ServiceProvider.GetRequiredService<SicafinDbContext>());
    }

    private static void Exitoso<T>(Resultado<T> r, string paso) =>
        Assert.True(r.EsExitoso, $"{paso}: " + string.Join(" | ", r.Errores.Select(e => e.Mensaje)));

    private static void EsPdf(byte[] bytes, params string[] expected)
    {
        using var pdf = PdfDocument.Open(bytes);
        Assert.True(pdf.NumberOfPages > 0);
        var text = string.Join(" ", pdf.GetPages().Select(p => p.Text));
        foreach (var value in expected) Assert.Contains(value, text);
    }

    private static async Task<Guid> SocioConCreditoDesembolsadoAsync(Mundo mundo, string doc, Guid? turnoId = null)
    {
        var usuario = mundo.Usuario;
        Guid sucursalId = await Db(mundo, db => Task.FromResult(db.Sucursales.First().Id));
        var socio = await Send(mundo, new RegistrarCliente(doc, "Cedula", "E2E", "Reporte", sucursalId, usuario));
        Exitoso(socio, "RegistrarCliente");
        Exitoso(await Send(mundo, new AprobarCliente(socio.Valor, usuario)), "AprobarCliente");

        Guid productoId, cajaId, personalId, efectivoId;
        using (var scope = mundo.Boot.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SicafinDbContext>();
            var prod = SICAFIN.Domain.Productos.ProductoCredito.Crear("E2E", 12m, 100m, 10000m, 24, 24m, false);
            var caja = Caja.Crear("E2E", sucursalId);
            var personal = Personal.Crear("E2E", "Cajero", "1710034065", "0999999999", sucursalId, false);
            db.ProductosCredito.Add(prod);
            db.Cajas.Add(caja);
            db.Personal.Add(personal);
            await db.SaveChangesAsync();
            productoId = prod.Id; cajaId = caja.Id; personalId = personal.Id;
            efectivoId = db.MediosPago.First(m => m.EsEfectivo).Id;
        }
        Guid turno = turnoId ?? (await Send(mundo, new AbrirTurno(cajaId, personalId, 20000m, usuario))).Valor;
        var solicitud = await Send(mundo, new SolicitarCredito(socio.Valor, productoId, 1200m, 12, usuario));
        Exitoso(solicitud, "SolicitarCredito");
        Exitoso(await Send(mundo, new AprobarCredito(solicitud.Valor, usuario)), "AprobarCredito");
        Exitoso(await Send(mundo, new DesembolsarCredito(solicitud.Valor, efectivoId, usuario, turno)),
            "DesembolsarCredito");
        return solicitud.Valor;
    }

    [Fact]
    public async Task Journey_Reportes_LibroBalanceYTabla_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("reportes");
        var creditoId = await SocioConCreditoDesembolsadoAsync(mundo, "1101010112");
        using var reportScope = mundo.Boot.Services.CreateScope();
        var reportes = reportScope.ServiceProvider.GetRequiredService<IServicioReportes>();

        var diario = await Send(mundo, new ConsultarLibroDiario(new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 3)));
        Exitoso(diario, "ConsultarLibroDiario");
        Assert.NotEmpty(diario.Valor);
        EsPdf(reportes.LibroDiarioPdf(diario.Valor, "E2E Libro"),
            ["E2E Libro", .. diario.Valor.SelectMany(l => new[] { l.Detalle, l.CuentaCodigo,
                l.Debe.ToString("N2", CultureInfo.InvariantCulture), l.Haber.ToString("N2", CultureInfo.InvariantCulture) })]);
        var excel = reportes.LibroExcel(diario.Valor);
        using (var book = new XLWorkbook(new MemoryStream(excel)))
        {
            var sheet = book.Worksheet("Diario");
            Assert.Equal(diario.Valor.Count + 1, sheet.LastRowUsed()!.RowNumber());
            Assert.Equal("Debe", sheet.Cell(1, 5).GetString());
            Assert.Equal("Haber", sheet.Cell(1, 6).GetString());
            for (var i = 0; i < diario.Valor.Count; i++)
            {
                var expected = diario.Valor[i];
                Assert.Equal(expected.Fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), sheet.Cell(i + 2, 1).GetString());
                Assert.Equal(expected.Numero, sheet.Cell(i + 2, 2).GetValue<int>());
                Assert.Equal(expected.Detalle, sheet.Cell(i + 2, 3).GetString());
                Assert.Equal(expected.CuentaCodigo, sheet.Cell(i + 2, 4).GetString());
                Assert.Equal(expected.Debe, sheet.Cell(i + 2, 5).GetValue<decimal>());
                Assert.Equal(expected.Haber, sheet.Cell(i + 2, 6).GetValue<decimal>());
            }
        }

        var balance = await Send(mundo, new ConsultarBalanceComprobacion(2026, 10));
        Exitoso(balance, "ConsultarBalanceComprobacion");
        Assert.NotEmpty(balance.Valor);
        Assert.Equal(balance.Valor.Sum(l => l.Debe), balance.Valor.Sum(l => l.Haber));
        EsPdf(reportes.BalancePdf(balance.Valor, "E2E Balance"),
            ["E2E Balance", .. balance.Valor.SelectMany(l => new[] { l.CuentaCodigo, l.CuentaNombre,
                l.SaldoDeudor.ToString("N2", CultureInfo.InvariantCulture), l.SaldoAcreedor.ToString("N2", CultureInfo.InvariantCulture) })]);

        var credito = await Send(mundo, new ObtenerCredito(creditoId));
        Exitoso(credito, "ObtenerCredito");
        Assert.Equal(12, credito.Valor.Cuotas.Count);
        Assert.Equal(1200m, credito.Valor.Cuotas.Sum(c => c.Capital));
        EsPdf(reportes.TablaAmortizacionPdf(credito.Valor),
            [credito.Valor.NumeroCredito, .. credito.Valor.Cuotas.SelectMany(c => new[] {
                c.Vencimiento.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                c.Capital.ToString("N2", CultureInfo.InvariantCulture), c.Interes.ToString("N2", CultureInfo.InvariantCulture),
                c.Total.ToString("N2", CultureInfo.InvariantCulture), c.Estado })]);
    }

    [Fact]
    public async Task Journey_Reportes_CarteraVencidaEnPdf_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("cartvenc");
        var usuario = mundo.Usuario;
        var creditoId = await SocioConCreditoDesembolsadoAsync(mundo, "1701234575");

        await Db(mundo, async db =>
        {
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE CuotaCredito SET Vencimiento = '2026-08-04' WHERE CreditoId = {0} AND Numero <= 3",
                creditoId);
            return 0;
        });
        var canasta = await Send(mundo, new CrearCanastaMora("E2E", "E2E Mora", 1, null, usuario));
        Exitoso(canasta, "CrearCanastaMora");
        Exitoso(await Send(mundo, new CrearRangoMora("E2E60", "De 31 a 90", 31, 90, 20m, canasta.Valor, usuario)),
            "CrearRangoMora");
        var mora = await Send(mundo, new CalificarMoraDiaria(usuario));
        Exitoso(mora, "CalificarMoraDiaria");

        var vencida = await Send(mundo, new ListarCarteraVencida());
        Exitoso(vencida, "ListarCarteraVencida");
        Assert.NotEmpty(vencida.Valor);

        using var reportScope = mundo.Boot.Services.CreateScope();
        EsPdf(reportScope.ServiceProvider.GetRequiredService<IServicioReportes>().CarteraVencidaPdf(vencida.Valor, "E2E Vencida"),
            ["E2E Vencida", .. vencida.Valor.SelectMany(f => new[] { f.NumeroCredito,
                f.SaldoCapital.ToString("N2", CultureInfo.InvariantCulture), f.TotalAdeudado.ToString("N2", CultureInfo.InvariantCulture), f.Rango })]);
    }

    [Fact]
    public async Task Journey_Respaldo_CopiaLibroSqlite_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("respaldo");
        await SocioConCreditoDesembolsadoAsync(mundo, "1002003000");

        using var backupScope = mundo.Boot.Services.CreateScope();
        var source = backupScope.ServiceProvider.GetRequiredService<SicafinDbContext>();
        var settings = new SqliteConnectionStringBuilder(source.Database.GetConnectionString());
        var destino = Path.Combine(Path.GetDirectoryName(settings.DataSource)!, "respaldo");
        var expected = await Snapshot(mundo.Boot);
        var ruta = await backupScope.ServiceProvider.GetRequiredService<IServicioRespaldo>().CrearAsync(destino);

        Assert.True(File.Exists(ruta), "El respaldo debe existir: " + ruta);
        Assert.StartsWith("sicafin-", Path.GetFileName(ruta));
        Assert.EndsWith(".db", Path.GetFileName(ruta));
        // Abrir la copia independiente prueba que se puede recuperar el libro cifrado completo.
        settings.DataSource = ruta;
        settings.Mode = SqliteOpenMode.ReadOnly;
        settings.Pooling = false;
        using var restored = new SqliteConnection(settings.ConnectionString);
        await restored.OpenAsync();
        using var integrity = restored.CreateCommand();
        integrity.CommandText = "PRAGMA integrity_check";
        Assert.Equal("ok", await integrity.ExecuteScalarAsync());
        Assert.Equal(expected, await Snapshot(restored));
    }
}
