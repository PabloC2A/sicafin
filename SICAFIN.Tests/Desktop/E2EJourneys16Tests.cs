using SICAFIN.Application.Ahorros.Comandos;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Common;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Desktop.Bootstrap;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Seguridad;
using SICAFIN.Domain.Common;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Tests.Desktop;

/// <summary>
/// Integración de journeys (parte 16): ecosistema del socio y gobierno de productos.
/// </summary>
[Collection("BootstrapLifecycle")]
public sealed class E2EJourneys16Tests : E2EJourneyTest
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
        var dir = Path.Combine(Path.GetTempPath(), $"sicafin-e2e16-{nombre}-" + Guid.NewGuid().ToString("N"));
        return Own(Bootstrapper.Iniciar(["--environment", "Development"],
            rutaDbOverride: Path.Combine(dir, "e2e.db"),
            claveDbOverride: $"E2E16-{nombre}-local",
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
    public async Task Journey_Socio_EcosistemaCompleto_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("ecosistema");
        var usuario = mundo.Usuario;

        Guid sucursalId = await Db(mundo, db => Task.FromResult(db.Sucursales.First().Id));
        var socio = await Send(mundo, new RegistrarCliente("1101010104", "Cedula", "E2E", "Eco", sucursalId, usuario));
        Exitoso(socio, "RegistrarCliente");
        Exitoso(await Send(mundo, new AprobarCliente(socio.Valor, usuario)), "AprobarCliente");
        var socioId = socio.Valor;

        Exitoso(await Send(mundo, new AgregarDireccion(socioId, "Domicilio", "Quito", "Pichincha", usuario,
            Calle: "Av. 6 de Diciembre")), "AgregarDireccion");
        Exitoso(await Send(mundo, new AgregarFamiliar(socioId, "Maria", "ReferenciaPersonal", usuario,
            Apellidos: "Lopez", Telefono: "0999999999")), "AgregarFamiliar");
        Exitoso(await Send(mundo, new AgregarIdentificador(socioId, "Pasaporte", "XYZ987654", usuario)),
            "AgregarIdentificador");

        var (dirs, fams, ids) = await Db(mundo, async db =>
        {
            var c = await db.Clientes
                .Include(x => x.Direcciones)
                .Include(x => x.Familiares)
                .Include(x => x.Identificadores)
                .SingleAsync(x => x.Id == socioId);
            return (c.Direcciones.Count, c.Familiares.Count, c.Identificadores.Count);
        });
        Assert.Equal(1, dirs);
        Assert.Equal(1, fams);
        Assert.Equal(2, ids); // cédula principal + pasaporte
    }

    [Fact]
    public async Task Journey_Producto_AjustarTasaAplicaAFuturas_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("tasa");
        var usuario = mundo.Usuario;

        var producto = await Send(mundo, new CrearProductoAhorro("E2E Vista", "Vista", 2.5m, usuario));
        Exitoso(producto, "CrearProductoAhorro");
        var sucursal = await Db(mundo, db => Task.FromResult(db.Sucursales.First().Id));
        var socio = await Send(mundo, new RegistrarCliente("1101010104", "Cedula", "E2E", "Tasa", sucursal, usuario));
        Exitoso(socio, "RegistrarCliente");
        Exitoso(await Send(mundo, new AprobarCliente(socio.Valor, usuario)), "AprobarCliente");
        var anterior = await Send(mundo, new AbrirCuentaAhorro(socio.Valor, producto.Valor, usuario));
        Exitoso(anterior, "AbrirCuentaAnterior");

        Exitoso(await Send(mundo, new ActualizarTasaAhorro(producto.Valor, 4m, usuario)), "ActualizarTasaAhorro");
        Assert.Equal(4m, await Db(mundo, async db =>
            (await db.ProductosAhorro.SingleAsync(p => p.Id == producto.Valor)).TasaInteresAnual));

        var futura = await Send(mundo, new AbrirCuentaAhorro(socio.Valor, producto.Valor, usuario));
        Exitoso(futura, "AbrirCuentaFutura");
        Assert.Equal(2.5m, await Db(mundo, async db => (await db.CuentasAhorro.SingleAsync(c => c.Id == anterior.Valor)).TasaPactada));
        Assert.Equal(4m, await Db(mundo, async db => (await db.CuentasAhorro.SingleAsync(c => c.Id == futura.Valor)).TasaPactada));

        // Tasa fuera de rango se rechaza.
        var mala = await Rejected(mundo.Boot, () => Send(mundo, new ActualizarTasaAhorro(producto.Valor, 150m, usuario)), "100");
        Assert.False(mala.EsExitoso);
    }

    [Fact]
    public async Task Journey_Producto_DesactivarAhorro_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("desactivar-ahorro");
        var usuario = mundo.Usuario;

        var producto = await Send(mundo, new CrearProductoAhorro("E2E Viejo", "Vista", 2.5m, usuario));
        Exitoso(producto, "CrearProductoAhorro");

        Exitoso(await Send(mundo, new DesactivarProductoAhorro(producto.Valor, usuario, "Fuera de vigencia")),
            "DesactivarProductoAhorro");
        Assert.False(await Db(mundo, async db =>
            (await db.ProductosAhorro.SingleAsync(p => p.Id == producto.Valor)).Activo));
        var sucursal = await Db(mundo, db => Task.FromResult(db.Sucursales.First().Id));
        var socio = await Send(mundo, new RegistrarCliente("1101010104", "Cedula", "E2E", "Inactivo", sucursal, usuario));
        Exitoso(socio, "RegistrarCliente");
        Exitoso(await Send(mundo, new AprobarCliente(socio.Valor, usuario)), "AprobarCliente");
        await Rejected(mundo.Boot, () => Send(mundo,
            new AbrirCuentaAhorro(socio.Valor, producto.Valor, usuario)), "producto de ahorro no está activo");
    }
}
