using SICAFIN.Application.Creditos.Comandos;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Comandos;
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
/// Integración de journeys (parte 13): desactivar producto, DPF anticipado y cierre contable.
/// </summary>
[Collection("BootstrapLifecycle")]
public sealed class E2EJourneys13Tests : E2EJourneyTest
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
        var dir = Path.Combine(Path.GetTempPath(), $"sicafin-e2e13-{nombre}-" + Guid.NewGuid().ToString("N"));
        return Own(Bootstrapper.Iniciar(["--environment", "Development"],
            rutaDbOverride: Path.Combine(dir, "e2e.db"),
            claveDbOverride: $"E2E13-{nombre}-local",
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
    public async Task Journey_Producto_DesactivarBloqueaUso_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("desactivar-prod");
        var usuario = mundo.Usuario;

        var producto = await Send(mundo, new CrearProductoCredito("E2E Viejo", 18m, 100m, 5000m, 24, usuario));
        Exitoso(producto, "CrearProductoCredito");

        Exitoso(await Send(mundo, new DesactivarProductoCredito(producto.Valor, usuario, "Fuera de vigencia")),
            "DesactivarProductoCredito");
        Assert.False(await Db(mundo, async db =>
            (await db.ProductosCredito.SingleAsync(p => p.Id == producto.Valor)).Activo));

        var sucursal = await Db(mundo, db => Task.FromResult(db.Sucursales.First().Id));
        var socio = await Send(mundo, new RegistrarCliente("1101010104", "Cedula", "E2E", "Producto", sucursal, usuario));
        Exitoso(socio, "RegistrarCliente");
        Exitoso(await Send(mundo, new AprobarCliente(socio.Valor, usuario)), "AprobarCliente");
        await Rejected(mundo.Boot, () => Send(mundo,
            new SolicitarCredito(socio.Valor, producto.Valor, 1000m, 12, usuario)), "producto de crédito no está activo");
    }

    [Fact]
    public async Task Journey_DPF_RetiroAnticipadoRechazado_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("dpf-anticipado");
        var usuario = mundo.Usuario;

        var producto = await Send(mundo, new CrearProductoAhorro("E2E PF", "PlazoFijo", 6m, usuario, PlazoMeses: 3));
        Exitoso(producto, "CrearProductoAhorro");

        Guid sucursalId = await Db(mundo, db => Task.FromResult(db.Sucursales.First().Id));
        var socio = await Send(mundo, new RegistrarCliente("1101010104", "Cedula", "E2E", "DPF", sucursalId, usuario));
        Exitoso(socio, "RegistrarCliente");
        Exitoso(await Send(mundo, new AprobarCliente(socio.Valor, usuario)), "AprobarCliente");

        (Guid cajaId, Guid personalId) = await Db(mundo, async db =>
        {
            var caja = Caja.Crear("E2E", sucursalId);
            var personal = Personal.Crear("E2E", "Cajero", "1710034065", "0999999999", sucursalId, false);
            db.Cajas.Add(caja);
            db.Personal.Add(personal);
            await db.SaveChangesAsync();
            return (caja.Id, personal.Id);
        });
        var turno = await Send(mundo, new AbrirTurno(cajaId, personalId, 20000m, usuario));
        Exitoso(turno, "AbrirTurno");
        Guid efectivoId = await Db(mundo, db => Task.FromResult(db.MediosPago.First(m => m.EsEfectivo).Id));

        var cuenta = await Send(mundo, new ConstituirDpf(socio.Valor, producto.Valor, 1000m, 90,
            efectivoId, turno.Valor, usuario));
        Exitoso(cuenta, "ConstituirDpf");

        // El plazo vence en 90 días: hoy no hay retiro ni liquidación.
        var retiro = await Rejected(mundo.Boot, () => Send(mundo, new RetirarAhorro(cuenta.Valor, 100m, efectivoId, usuario,
            TurnoId: turno.Valor)), "retiros anticipados");
        Assert.False(retiro.EsExitoso);
    }

    [Fact]
    public async Task Journey_Contabilidad_CierreMensualBloquea_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("cierre-contable");
        var usuario = mundo.Usuario;

        Guid sucursalId = await Db(mundo, db => Task.FromResult(db.Sucursales.First().Id));
        var cierre = await Send(mundo, new RegistrarCierreContable(sucursalId, new DateOnly(2026, 9, 30),
            usuario, "E2E mensual"));
        Exitoso(cierre, "RegistrarCierreContable");

        var bloquea = await Db(mundo, async db =>
        {
            var c = await db.CierresContables.SingleAsync(x => x.Id == cierre.Valor);
            return c.Bloquea(new DateOnly(2026, 9, 15)) && !c.Bloquea(new DateOnly(2026, 10, 1));
        });
        Assert.True(bloquea);

        var producto = await Send(mundo, new CrearProductoAhorro("E2E Cierre", "Vista", 2.5m, usuario));
        Exitoso(producto, "CrearProductoAhorro");
        var socio = await Send(mundo, new RegistrarCliente("1101010104", "Cedula", "E2E", "Cierre", sucursalId, usuario));
        Exitoso(socio, "RegistrarCliente");
        Exitoso(await Send(mundo, new AprobarCliente(socio.Valor, usuario)), "AprobarCliente");
        var cuenta = await Send(mundo, new AbrirCuentaAhorro(socio.Valor, producto.Valor, usuario));
        Exitoso(cuenta, "AbrirCuentaAhorro");
        await Db(mundo, async db =>
        {
            var c = await db.CuentasAhorro.SingleAsync(c => c.Id == cuenta.Valor);
            c.Depositar(100m, usuario);
            await db.SaveChangesAsync();
            return 0;
        });
        // Octubre queda abierto después del cierre de septiembre.
        Exitoso(await Send(mundo, new AplicarCargoAhorro(cuenta.Valor, 5m, usuario, "Antes del cierre")), "Cargo permitido");
        Exitoso(await Send(mundo, new RegistrarCierreContable(sucursalId, new DateOnly(2026, 10, 3), usuario, "Cierre vigente")), "Cierre vigente");
        await Rejected(mundo.Boot, () => Send(mundo,
            new AplicarCargoAhorro(cuenta.Valor, 5m, usuario, "Después del cierre")), "bloqueada por el cierre contable");
    }
}
