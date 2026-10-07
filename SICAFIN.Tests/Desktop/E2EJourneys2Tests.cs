using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Application.Contabilidad.Dtos;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Desktop.Bootstrap;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Seguridad;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Productos;
using SICAFIN.Domain.Personal;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Tests.Desktop;

/// <summary>
/// Integración de journeys (parte 2): ahorro, caja y contabilidad punta a punta.
/// </summary>
[Collection("BootstrapLifecycle")]
public sealed class E2EJourneys2Tests : E2EJourneyTest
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
        var dir = Path.Combine(Path.GetTempPath(), $"sicafin-e2e2-{nombre}-" + Guid.NewGuid().ToString("N"));
        return Own(Bootstrapper.Iniciar(["--environment", "Development"],
            rutaDbOverride: Path.Combine(dir, "e2e.db"),
            claveDbOverride: $"E2E2-{nombre}-local",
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

    private static async Task<Resultado<T>> Send<T>(Mundo mundo, IRequest<Resultado<T>> comando)
    {
        using var scope = mundo.Boot.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<SesionActual>().Iniciar(mundo.Sesion);
        return await scope.ServiceProvider.GetRequiredService<IMediator>().Send(comando);
    }

    private static async Task<T> Db<T>(Mundo mundo, Func<SicafinDbContext, Task<T>> leer)
    {
        using var scope = mundo.Boot.Services.CreateScope();
        return await leer(scope.ServiceProvider.GetRequiredService<SicafinDbContext>());
    }

    private static void Exitoso<T>(Resultado<T> r, string paso) =>
        Assert.True(r.EsExitoso, $"{paso}: " + string.Join(" | ", r.Errores.Select(e => e.Mensaje)));

    [Fact]
    public async Task Journey_Ahorro_AperturaDepositoRetiro_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("ahorro");
        var usuario = mundo.Usuario;

        var producto = await Send(mundo, new CrearProductoAhorro("E2E Vista", "Vista", 2.5m, usuario));
        Exitoso(producto, "CrearProductoAhorro");

        Guid sucursalId = await Db(mundo, db => Task.FromResult(db.Sucursales.First().Id));
        var socio = await Send(mundo, new RegistrarCliente("1101010104", "Cedula", "E2E", "Ahorro", sucursalId, usuario));
        Exitoso(socio, "RegistrarCliente");
        Exitoso(await Send(mundo, new AprobarCliente(socio.Valor, usuario)), "AprobarCliente");

        Guid efectivoId = await Db(mundo, db => Task.FromResult(db.MediosPago.First(m => m.EsEfectivo).Id));
        (Guid cajaAh, Guid personalAh) = await Db(mundo, async db =>
        {
            var suc = db.Sucursales.First().Id;
            var caja = Caja.Crear("E2E ahorro", suc);
            var personal = Personal.Crear("E2E", "Cajero", "1710034065", "0999999999", suc, false);
            db.Cajas.Add(caja);
            db.Personal.Add(personal);
            await db.SaveChangesAsync();
            return (caja.Id, personal.Id);
        });
        var turnoAh = await Send(mundo, new AbrirTurno(cajaAh, personalAh, 5000m, usuario));
        Exitoso(turnoAh, "AbrirTurnoAhorro");

        var cuenta = await Send(mundo, new AbrirCuentaAhorro(socio.Valor, producto.Valor, usuario,
            DepositoInicial: 200m, MedioPagoId: efectivoId, TurnoId: turnoAh.Valor));
        Exitoso(cuenta, "AbrirCuentaAhorro");

        Exitoso(await Send(mundo, new DepositarAhorro(cuenta.Valor, 150m, efectivoId, usuario, TurnoId: turnoAh.Valor)), "DepositarAhorro");
        Exitoso(await Send(mundo, new RetirarAhorro(cuenta.Valor, 100m, efectivoId, usuario, TurnoId: turnoAh.Valor)), "RetirarAhorro");

        var saldo = await Db(mundo, async db =>
            (await db.CuentasAhorro.SingleAsync(c => c.Id == cuenta.Valor)).Saldo);
        Assert.Equal(250m, saldo);
    }

    [Fact]
    public async Task Journey_Caja_TurnoConArqueoExacto_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("caja");
        var usuario = mundo.Usuario;

        (Guid cajaId, Guid personalId) = await Db(mundo, async db =>
        {
            var sucursalId = db.Sucursales.First().Id;
            var caja = Caja.Crear("E2E", sucursalId);
            var personal = Personal.Crear("E2E", "Cajero", "1710034065", "0999999999", sucursalId, false);
            db.Cajas.Add(caja);
            db.Personal.Add(personal);
            await db.SaveChangesAsync();
            return (caja.Id, personal.Id);
        });

        var turno = await Send(mundo, new AbrirTurno(cajaId, personalId, 1000m, usuario));
        Exitoso(turno, "AbrirTurno");

        Exitoso(await Send(mundo, new RegistrarMovimientoTurno(turno.Valor, "Entrada", 200m, usuario, "Deposito")), "Entrada");
        Exitoso(await Send(mundo, new RegistrarMovimientoTurno(turno.Valor, "Salida", 150m, usuario, "Retiro")), "Salida");

        var cierre = await Send(mundo, new CerrarTurno(turno.Valor, 1050m, usuario));
        Exitoso(cierre, "CerrarTurno");

        var (saldo, diferencia, abierto) = await Db(mundo, async db =>
        {
            var t = await db.TurnosCaja.SingleAsync(t => t.Id == turno.Valor);
            return (t.SaldoSistema, t.Diferencia, t.EstaAbierto);
        });
        Assert.Equal(1050m, saldo);
        Assert.Equal(0m, diferencia);
        Assert.False(abierto);
    }

    [Fact]
    public async Task Journey_AsientoManual_PublicadoYBalanceado_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("asiento");
        var usuario = mundo.Usuario;

        var numero = await Send(mundo, new RegistrarAsientoManual(
            "Ingresos", new DateOnly(2026, 10, 3), "E2E manual", null, usuario,
            [new PartidaDto("1.1.01.05.05", 100m, 0m), new PartidaDto("2.1.01.35.05", 0m, 100m)]));
        Exitoso(numero, "RegistrarAsientoManual");

        var (estado, debe, haber) = await Db(mundo, async db =>
        {
            var a = await db.AsientosContables.Include(x => x.Partidas).FirstAsync(x => x.Numero == numero.Valor);
            return (a.Estado, a.TotalDebe, a.TotalHaber);
        });
        Assert.Equal(SICAFIN.Domain.Contabilidad.EstadoAsiento.Publicado, estado);
        Assert.Equal(100m, debe);
        Assert.Equal(100m, haber);
    }
}
