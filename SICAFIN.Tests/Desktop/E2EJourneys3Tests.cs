using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Aportes.Comandos;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Common;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Desktop.Bootstrap;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Seguridad;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Personal;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Tests.Desktop;

/// <summary>
/// Integración de journeys (parte 3): aportes, ciclo de vida del socio y cargos.
/// </summary>
[Collection("BootstrapLifecycle")]
public sealed class E2EJourneys3Tests : E2EJourneyTest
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
        var dir = Path.Combine(Path.GetTempPath(), $"sicafin-e2e3-{nombre}-" + Guid.NewGuid().ToString("N"));
        return Own(Bootstrapper.Iniciar(["--environment", "Development"],
            rutaDbOverride: Path.Combine(dir, "e2e.db"),
            claveDbOverride: $"E2E3-{nombre}-local",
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
        var turno = await Send(mundo, new AbrirTurno(cajaId, personalId, 5000m, usuario));
        Exitoso(turno, "AbrirTurno");
        return turno.Valor;
    }

    [Fact]
    public async Task Journey_Aportes_CompraCertificados_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("aportes");
        var usuario = mundo.Usuario;

        var producto = await Send(mundo, new CrearProductoAporte("E2E Aporte", 10m, usuario));
        Exitoso(producto, "CrearProductoAporte");

        var socioId = await SocioActivoAsync(mundo, "1101010104");
        var turnoId = await TurnoAbiertoAsync(mundo);
        Guid efectivoId = await Db(mundo, db => Task.FromResult(db.MediosPago.First(m => m.EsEfectivo).Id));

        var cuenta = await Send(mundo, new AbrirCuentaAporte(socioId, producto.Valor, usuario));
        Exitoso(cuenta, "AbrirCuentaAporte");

        Exitoso(await Send(mundo, new ComprarCertificados(cuenta.Valor, 5, efectivoId, usuario, TurnoId: turnoId)),
            "ComprarCertificados");

        var (certificados, total) = await Db(mundo, async db =>
        {
            var c = await db.CuentasAporte.SingleAsync(x => x.Id == cuenta.Valor);
            return (c.Certificados, c.Total);
        });
        Assert.Equal(5, certificados);
        Assert.Equal(50m, total);
    }

    [Fact]
    public async Task Journey_Socio_SuspenderReactivarCerrar_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("ciclo");
        var usuario = mundo.Usuario;
        var socioId = await SocioActivoAsync(mundo, "1701234567");

        Exitoso(await Send(mundo, new SuspenderCliente(socioId, usuario, "Mora")), "SuspenderCliente");
        Assert.Equal(EstadoCliente.Suspendido,
            await Db(mundo, async db => (await db.Clientes.SingleAsync(c => c.Id == socioId)).Estado));

        Exitoso(await Send(mundo, new ReactivarCliente(socioId, usuario)), "ReactivarCliente");
        Assert.Equal(EstadoCliente.Activo,
            await Db(mundo, async db => (await db.Clientes.SingleAsync(c => c.Id == socioId)).Estado));

        Exitoso(await Send(mundo, new CerrarCliente(socioId, usuario, "Retiro")), "CerrarCliente");
        Assert.Equal(EstadoCliente.Cerrado,
            await Db(mundo, async db => (await db.Clientes.SingleAsync(c => c.Id == socioId)).Estado));
    }

    [Fact]
    public async Task Journey_Cargo_AplicarYCobrar_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("cargo");
        var usuario = mundo.Usuario;

        var socioId = await SocioActivoAsync(mundo, "1710034065");
        var turnoId = await TurnoAbiertoAsync(mundo);
        Guid efectivoId = await Db(mundo, db => Task.FromResult(db.MediosPago.First(m => m.EsEfectivo).Id));

        var catalogo = await Send(mundo, new CrearCargo("E2E multa", 25m, "Cliente", "Manual", usuario));
        Exitoso(catalogo, "CrearCargo");

        var aplicado = await Send(mundo, new AplicarCargo(socioId, catalogo.Valor, usuario));
        Exitoso(aplicado, "AplicarCargo");

        Exitoso(await Send(mundo, new PagarCargo(aplicado.Valor, 25m, efectivoId, usuario, TurnoId: turnoId)),
            "PagarCargo");

        var (saldo, estado) = await Db(mundo, async db =>
        {
            var c = await db.CargosCliente.SingleAsync(x => x.Id == aplicado.Valor);
            return (c.SaldoPendiente, c.Estado);
        });
        Assert.Equal(0m, saldo);
        Assert.Equal(EstadoCargoCliente.Pagado, estado);
    }
}
