using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Application.Contabilidad.Consultas;
using SICAFIN.Application.Contabilidad.Dtos;
using SICAFIN.Application.Personal.Comandos;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Desktop.Bootstrap;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Seguridad;
using SICAFIN.Domain.Common;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Tests.Desktop;

/// <summary>
/// Integración de journeys (parte 17): balance, edición del ecosistema y personal.
/// </summary>
[Collection("BootstrapLifecycle")]
public sealed class E2EJourneys17Tests : E2EJourneyTest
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
        var dir = Path.Combine(Path.GetTempPath(), $"sicafin-e2e17-{nombre}-" + Guid.NewGuid().ToString("N"));
        return Own(Bootstrapper.Iniciar(["--environment", "Development"],
            rutaDbOverride: Path.Combine(dir, "e2e.db"),
            claveDbOverride: $"E2E17-{nombre}-local",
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
    public async Task Journey_Contabilidad_BalanceCuadrado_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("balance");
        var usuario = mundo.Usuario;

        Exitoso(await Send(mundo, new RegistrarAsientoManual(
            "Ingresos", new DateOnly(2026, 10, 3), "E2E balance", null, usuario,
            [new PartidaDto("1.1.01.05.05", 250m, 0m), new PartidaDto("2.1.01.35.05", 0m, 250m)])),
            "RegistrarAsientoManual");

        var lineas = await Send(mundo, new ConsultarBalanceComprobacion(2026, 10));
        Exitoso(lineas, "ConsultarBalanceComprobacion");
        Assert.NotEmpty(lineas.Valor);
        Assert.Equal(lineas.Valor.Sum(l => l.Debe), lineas.Valor.Sum(l => l.Haber));
        Assert.Contains(lineas.Valor, l => l.CuentaCodigo == "1.1.01.05.05" && l.Debe == 250m);
    }

    [Fact]
    public async Task Journey_Socio_EditarDireccionYEliminarFamiliar_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("editar-eco");
        var usuario = mundo.Usuario;

        Guid sucursalId = await Db(mundo, db => Task.FromResult(db.Sucursales.First().Id));
        var socio = await Send(mundo, new RegistrarCliente("1101010104", "Cedula", "E2E", "Eco", sucursalId, usuario));
        Exitoso(socio, "RegistrarCliente");
        Exitoso(await Send(mundo, new AprobarCliente(socio.Valor, usuario)), "AprobarCliente");
        var socioId = socio.Valor;

        var dir = await Send(mundo, new AgregarDireccion(socioId, "Domicilio", "Quito", "Pichincha", usuario,
            Calle: "Av. 1"));
        Exitoso(dir, "AgregarDireccion");
        var fam = await Send(mundo, new AgregarFamiliar(socioId, "Maria", "ReferenciaPersonal", usuario));
        Exitoso(fam, "AgregarFamiliar");

        Exitoso(await Send(mundo, new ActualizarDireccion(socioId, dir.Valor, "Domicilio", "Cuenca", "Azuay",
            usuario, Calle: "Calle 2")), "ActualizarDireccion");
        Exitoso(await Send(mundo, new EliminarFamiliar(socioId, fam.Valor, usuario)), "EliminarFamiliar");

        var (ciudad, nFams) = await Db(mundo, async db =>
        {
            var c = await db.Clientes
                .Include(x => x.Direcciones)
                .Include(x => x.Familiares)
                .SingleAsync(x => x.Id == socioId);
            return (c.Direcciones.Single(d => d.Id == dir.Valor).Ciudad, c.Familiares.Count);
        });
        Assert.Equal("Cuenca", ciudad);
        Assert.Equal(0, nFams);
    }

    [Fact]
    public async Task Journey_Personal_Desactivar_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("desactivar-personal");
        var usuario = mundo.Usuario;

        Guid sucursalId = await Db(mundo, db => Task.FromResult(db.Sucursales.First().Id));
        var empleado = await Send(mundo, new CrearPersonal("E2E", "Empleado", "1710034065", "0999999999",
            sucursalId, false, usuario));
        Exitoso(empleado, "CrearPersonal");

        Exitoso(await Send(mundo, new DesactivarPersonal(empleado.Valor, usuario)), "DesactivarPersonal");
        Assert.False(await Db(mundo, async db =>
            (await db.Personal.SingleAsync(p => p.Id == empleado.Valor)).Activo));
    }
}
