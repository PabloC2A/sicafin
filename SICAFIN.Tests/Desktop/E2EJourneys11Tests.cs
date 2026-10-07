using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Common;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Desktop.Bootstrap;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Seguridad;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Personal;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Tests.Desktop;

/// <summary>
/// Integración de journeys (parte 11): rechazos y retiro.
/// </summary>
[Collection("BootstrapLifecycle")]
public sealed class E2EJourneys11Tests : E2EJourneyTest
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
        var dir = Path.Combine(Path.GetTempPath(), $"sicafin-e2e11-{nombre}-" + Guid.NewGuid().ToString("N"));
        return Own(Bootstrapper.Iniciar(["--environment", "Development"],
            rutaDbOverride: Path.Combine(dir, "e2e.db"),
            claveDbOverride: $"E2E11-{nombre}-local",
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

    private static async Task<Guid> SocioPendienteAsync(Mundo mundo, string cedula)
    {
        var usuario = mundo.Usuario;
        Guid sucursalId = await Db(mundo, db => Task.FromResult(db.Sucursales.First().Id));
        var socio = await Send(mundo, new RegistrarCliente(cedula, "Cedula", "E2E", "Journey", sucursalId, usuario));
        Exitoso(socio, "RegistrarCliente");
        return socio.Valor;
    }

    [Fact]
    public async Task Journey_Socio_RechazarConMotivo_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("rechazar-socio");
        var usuario = mundo.Usuario;
        var socioId = await SocioPendienteAsync(mundo, "1101010104");

        Exitoso(await Send(mundo, new RechazarCliente(socioId, usuario, "Documentación incompleta")),
            "RechazarCliente");

        var (estado, motivo) = await Db(mundo, async db =>
        {
            var c = await db.Clientes.SingleAsync(x => x.Id == socioId);
            return (c.Estado, c.MotivoRechazo);
        });
        Assert.Equal(EstadoCliente.Rechazado, estado);
        Assert.Equal("Documentación incompleta", motivo);
    }

    [Fact]
    public async Task Journey_Socio_RetiroVoluntario_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("retirar-socio");
        var usuario = mundo.Usuario;
        var socioId = await SocioPendienteAsync(mundo, "1701234567");

        Exitoso(await Send(mundo, new AprobarCliente(socioId, usuario)), "AprobarCliente");
        Exitoso(await Send(mundo, new RetirarCliente(socioId, usuario, "A solicitud")), "RetirarCliente");

        Assert.Equal(EstadoCliente.Retirado, await Db(mundo, async db =>
            (await db.Clientes.SingleAsync(x => x.Id == socioId)).Estado));
    }

    [Fact]
    public async Task Journey_Credito_RechazarConMotivo_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("rechazar-credito");
        var usuario = mundo.Usuario;
        var socioId = await SocioPendienteAsync(mundo, "1710034065");
        Exitoso(await Send(mundo, new AprobarCliente(socioId, usuario)), "AprobarCliente");

        Guid productoId;
        using (var scope = mundo.Boot.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SicafinDbContext>();
            var prod = SICAFIN.Domain.Productos.ProductoCredito.Crear("E2E", 12m, 100m, 10000m, 24, 24m, false);
            db.ProductosCredito.Add(prod);
            await db.SaveChangesAsync();
            productoId = prod.Id;
        }

        var solicitud = await Send(mundo, new SolicitarCredito(socioId, productoId, 1200m, 12, usuario));
        Exitoso(solicitud, "SolicitarCredito");

        Exitoso(await Send(mundo, new RechazarCredito(solicitud.Valor, "Sin capacidad de pago", usuario)),
            "RechazarCredito");

        var (estado, motivo) = await Db(mundo, async db =>
        {
            var c = await db.Creditos.SingleAsync(x => x.Id == solicitud.Valor);
            return (c.Estado, c.MotivoRechazo);
        });
        Assert.Equal(EstadoCredito.Rechazado, estado);
        Assert.Equal("Sin capacidad de pago", motivo);
    }
}
