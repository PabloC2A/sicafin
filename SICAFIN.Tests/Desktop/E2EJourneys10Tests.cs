using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Aportes.Comandos;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Common;
using SICAFIN.Application.Personal.Comandos;
using SICAFIN.Application.Productos.Comandos;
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
/// Integración de journeys (parte 10): cargo al ahorro, excedentes/dividendo y oficial del socio.
/// </summary>
[Collection("BootstrapLifecycle")]
public sealed class E2EJourneys10Tests : E2EJourneyTest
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
        var dir = Path.Combine(Path.GetTempPath(), $"sicafin-e2e10-{nombre}-" + Guid.NewGuid().ToString("N"));
        return Own(Bootstrapper.Iniciar(["--environment", "Development"],
            rutaDbOverride: Path.Combine(dir, "e2e.db"),
            claveDbOverride: $"E2E10-{nombre}-local",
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

    private static async Task<Guid> SocioActivoAsync(Mundo mundo, string cedula)
    {
        var usuario = mundo.Usuario;
        Guid sucursalId = await Db(mundo, db => Task.FromResult(db.Sucursales.First().Id));
        var socio = await Send(mundo, new RegistrarCliente(cedula, "Cedula", "E2E", "Journey", sucursalId, usuario));
        Exitoso(socio, "RegistrarCliente");
        Exitoso(await Send(mundo, new AprobarCliente(socio.Valor, usuario)), "AprobarCliente");
        return socio.Valor;
    }

    private static async Task<Guid> TurnoAbiertoAsync(Mundo mundo)
    {
        var usuario = mundo.Usuario;
        (Guid cajaId, Guid personalId) = await Db(mundo, async db =>
        {
            var suc = db.Sucursales.First().Id;
            var caja = Caja.Crear("E2E", suc);
            var personal = Personal.Crear("E2E", "Cajero", "1710034065", "0999999999", suc, false);
            db.Cajas.Add(caja);
            db.Personal.Add(personal);
            await db.SaveChangesAsync();
            return (caja.Id, personal.Id);
        });
        var turno = await Send(mundo, new AbrirTurno(cajaId, personalId, 20000m, usuario));
        Exitoso(turno, "AbrirTurno");
        return turno.Valor;
    }

    [Fact]
    public async Task Journey_Ahorro_CargoMantenimientoDescuenta_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("cargo-ahorro");
        var usuario = mundo.Usuario;

        var producto = await Send(mundo, new CrearProductoAhorro("E2E Vista", "Vista", 2.5m, usuario));
        Exitoso(producto, "CrearProductoAhorro");

        var socioId = await SocioActivoAsync(mundo, "1101010104");
        var turnoId = await TurnoAbiertoAsync(mundo);
        Guid efectivoId = await Db(mundo, db => Task.FromResult(db.MediosPago.First(m => m.EsEfectivo).Id));

        var cuenta = await Send(mundo, new AbrirCuentaAhorro(socioId, producto.Valor, usuario,
            DepositoInicial: 500m, MedioPagoId: efectivoId, TurnoId: turnoId));
        Exitoso(cuenta, "AbrirCuentaAhorro");

        Exitoso(await Send(mundo, new AplicarCargoAhorro(cuenta.Valor, 25m, usuario, "Mantenimiento")),
            "AplicarCargoAhorro");

        Assert.Equal(475m, await Db(mundo, async db =>
            (await db.CuentasAhorro.SingleAsync(c => c.Id == cuenta.Valor)).Saldo));
    }

    [Fact]
    public async Task Journey_Aporte_ExcedenteYPagoDividendo_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("dividendo");
        var usuario = mundo.Usuario;

        var producto = await Send(mundo, new CrearProductoAporte("E2E Aporte", 10m, usuario));
        Exitoso(producto, "CrearProductoAporte");

        var socio1 = await SocioActivoAsync(mundo, "1101010104");
        var socio2 = await SocioActivoAsync(mundo, "1701234567");
        var turnoId = await TurnoAbiertoAsync(mundo);
        Guid efectivoId = await Db(mundo, db => Task.FromResult(db.MediosPago.First(m => m.EsEfectivo).Id));

        async Task<Guid> SocioConCuenta(Guid socio)
        {
            var cuenta = await Send(mundo, new AbrirCuentaAporte(socio, producto.Valor, usuario));
            Exitoso(cuenta, "AbrirCuentaAporte");
            Exitoso(await Send(mundo, new ComprarCertificados(cuenta.Valor, 10, efectivoId, usuario, TurnoId: turnoId)),
                "ComprarCertificados");
            return cuenta.Valor;
        }

        var cuenta1 = await SocioConCuenta(socio1);
        _ = await SocioConCuenta(socio2);

        // La asamblea distribuye 100 del ejercicio entre las cuentas.
        var distribuidas = await Send(mundo, new DistribuirExcedentes(2025, 100m, usuario));
        Exitoso(distribuidas, "DistribuirExcedentes");
        Assert.Equal(2, distribuidas.Valor);

        var pagado = await Send(mundo, new PagarDividendo(cuenta1, efectivoId, usuario, TurnoId: turnoId));
        Exitoso(pagado, "PagarDividendo");
        Assert.Equal(50m, pagado.Valor);
    }

    [Fact]
    public async Task Journey_Socio_AsignarYQuitarOficial_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("oficial");
        var usuario = mundo.Usuario;

        Guid sucursalId = await Db(mundo, db => Task.FromResult(db.Sucursales.First().Id));
        var oficial = await Send(mundo, new CrearPersonal("Ofi", "E2E", "1710034065", "0999999999",
            sucursalId, true, usuario, Puesto: "Oficial"));
        Exitoso(oficial, "CrearPersonal");

        var socioId = await SocioActivoAsync(mundo, "1701234567");

        Exitoso(await Send(mundo, new AsignarOficialCliente(socioId, oficial.Valor, usuario)),
            "AsignarOficial");
        Assert.Equal(oficial.Valor, await Db(mundo, async db =>
            (await db.Clientes.SingleAsync(c => c.Id == socioId)).OficialId));

        Exitoso(await Send(mundo, new AsignarOficialCliente(socioId, null, usuario)), "QuitarOficial");
        Assert.Null(await Db(mundo, async db =>
            (await db.Clientes.SingleAsync(c => c.Id == socioId)).OficialId));
    }
}
