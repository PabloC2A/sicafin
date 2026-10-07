using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Desktop.Bootstrap;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Seguridad;
using SICAFIN.Domain.Common;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Tests.Desktop;

/// <summary>
/// Integración de journeys (parte 21): catálogos admin (impuestos, medios de pago, misceláneos).
/// </summary>
[Collection("BootstrapLifecycle")]
public sealed class E2EJourneys21Tests : E2EJourneyTest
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
        var dir = Path.Combine(Path.GetTempPath(), $"sicafin-e2e21-{nombre}-" + Guid.NewGuid().ToString("N"));
        return Own(Bootstrapper.Iniciar(["--environment", "Development"],
            rutaDbOverride: Path.Combine(dir, "e2e.db"),
            claveDbOverride: $"E2E21-{nombre}-local",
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

    [Fact]
    public async Task Journey_Impuestos_GrupoYTramo_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("impuestos");
        var usuario = mundo.Usuario;

        Exitoso(await Send(mundo, new CrearCuentaContable("7", "E2E Clase fiscal", false, usuario)),
            "CrearCuentaContable(clase)");
        Exitoso(await Send(mundo, new CrearCuentaContable("7.9", "E2E Grupo fiscal", false, usuario)),
            "CrearCuentaContable(grupo)");
        Exitoso(await Send(mundo, new CrearCuentaContable("7.9.01", "E2E Debe fiscal", true, usuario)),
            "CrearCuentaContable(debe)");
        Exitoso(await Send(mundo, new CrearCuentaContable("7.9.02", "E2E Haber fiscal", true, usuario)),
            "CrearCuentaContable(haber)");

        var grupo = await Send(mundo, new CrearGrupoImpuesto("E2E IVA", "Prueba", usuario));
        Exitoso(grupo, "CrearGrupoImpuesto");

        Exitoso(await Send(mundo, new AgregarTramoImpuesto(grupo.Valor, "E2E Tarifa 12%",
            12m, new DateOnly(2026, 1, 1), null, "7.9.01", "7.9.02", usuario)), "AgregarTramoImpuesto");

        var tarifa = await Db(mundo, async db =>
            (await db.GruposImpuestos.Include(g => g.Tramos).SingleAsync(g => g.Id == grupo.Valor))
            .Tramos.Single(t => t.Nombre == "E2E Tarifa 12%").Porcentaje);
        Assert.Equal(12m, tarifa);
    }

    [Fact]
    public async Task Journey_MedioPago_DesactivarBloqueaDesembolso_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("mediopago");
        var usuario = mundo.Usuario;

        var medio = await Send(mundo, new CrearMedioPago("E2E Cheque", false, usuario));
        Exitoso(medio, "CrearMedioPago");

        Guid sucursalId = await Db(mundo, db => Task.FromResult(db.Sucursales.First().Id));
        var socio = await Send(mundo, new RegistrarCliente("1101010112", "Cedula", "E2E", "Cheque", sucursalId, usuario));
        Exitoso(socio, "RegistrarCliente");
        Exitoso(await Send(mundo, new AprobarCliente(socio.Valor, usuario)), "AprobarCliente");

        Guid productoId = await Db(mundo, async db =>
        {
            var prod = SICAFIN.Domain.Productos.ProductoCredito.Crear("E2E", 12m, 100m, 10000m, 24, 24m, false);
            db.ProductosCredito.Add(prod);
            await db.SaveChangesAsync();
            return prod.Id;
        });

        async Task<Guid> CreditoAprobadoAsync()
        {
            var sol = await Send(mundo, new SolicitarCredito(socio.Valor, productoId, 1200m, 12, usuario));
            Exitoso(sol, "SolicitarCredito");
            Exitoso(await Send(mundo, new AprobarCredito(sol.Valor, usuario)), "AprobarCredito");
            return sol.Valor;
        }

        var primero = await CreditoAprobadoAsync();
        Exitoso(await Send(mundo, new DesembolsarCredito(primero, medio.Valor, usuario, null)),
            "DesembolsarCredito(cheque activo)");

        Exitoso(await Send(mundo, new DesactivarMedioPago(medio.Valor, usuario)), "DesactivarMedioPago");
        Assert.False(await Db(mundo, async db => (await db.MediosPago.FindAsync(medio.Valor))!.Activo));

        var segundo = await CreditoAprobadoAsync();
        var intento = await Rejected(mundo.Boot, () => Send(mundo, new DesembolsarCredito(segundo, medio.Valor, usuario, null)), "no está activo");
        Assert.False(intento.EsExitoso, "Medio inactivo no debe desembolsar");
        Assert.Contains(intento.Errores, e => e.Mensaje.Contains("no está activo"));
    }

    [Fact]
    public async Task Journey_Catalogos_MonedaFondoCanastaYResumen_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("miscelaneos");
        var usuario = mundo.Usuario;

        var moneda = await Send(mundo, new CrearMoneda("XEU", "E2E Euro prueba", 2, 1m, usuario));
        Exitoso(moneda, "CrearMoneda");

        var fondo = await Send(mundo, new CrearFondo("E2E Fondo prueba", "Prueba", usuario));
        Exitoso(fondo, "CrearFondo");

        var producto = await Send(mundo, new CrearProductoCredito("E2E Mapeo", 12m, 100m, 10000m, 24, usuario));
        Exitoso(producto, "CrearProductoCredito");
        var canasta = await Send(mundo, new CrearCanastaMora("E2EM", "E2E Mapeo", 1, null, usuario));
        Exitoso(canasta, "CrearCanastaMora");
        Exitoso(await Send(mundo, new MapearProductoCanasta(producto.Valor, canasta.Valor, usuario)),
            "MapearProductoCanasta");
        Assert.Equal(1, await Db(mundo, db =>
            db.MapeosProductoCanasta.CountAsync(m => m.ProductoCreditoId == producto.Valor)));

        var (oficina, monedaBase) = await Db(mundo, db => Task.FromResult(
            (db.Sucursales.First().Codigo, db.Monedas.First(m => m.Codigo == "USD").Codigo)));
        var resumen = await Send(mundo, new RegistrarResumenAnual(2025, "3.1.01", oficina, monedaBase,
            1000m, 1000m, usuario));
        Exitoso(resumen, "RegistrarResumenAnual");
        Assert.True(await Db(mundo, db =>
            db.ResumenesAnuales.AnyAsync(r => r.Id == resumen.Valor)));

        var duplicado = await Rejected(mundo.Boot, () => Send(mundo, new RegistrarResumenAnual(2025, "3.1.01", oficina, monedaBase,
            500m, 500m, usuario)), "existe");
        Assert.False(duplicado.EsExitoso, "Resumen duplicado debe rechazarse");
    }
}
