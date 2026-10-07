using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Common;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Application.Seguridad.Consultas;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Desktop.Bootstrap;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Seguridad;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Tests.Desktop;

/// <summary>
/// Integración de journeys (parte 24): catálogos admin restantes (cargos, feriados,
/// procesos programados, productos y lecturas de seguridad).
/// </summary>
[Collection("BootstrapLifecycle")]
public sealed class E2EJourneys24Tests : E2EJourneyTest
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
        var dir = Path.Combine(Path.GetTempPath(), $"sicafin-e2e24-{nombre}-" + Guid.NewGuid().ToString("N"));
        return Own(Bootstrapper.Iniciar(["--environment", "Development"],
            rutaDbOverride: Path.Combine(dir, "e2e.db"),
            claveDbOverride: $"E2E24-{nombre}-local",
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
    public async Task Journey_CargoCatalogo_ActualizarYDesactivar_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("cargocat");
        var usuario = mundo.Usuario;

        var cargo = await Send(mundo, new CrearCargo("E2E Papelería", 2.50m, "Cliente", "Manual", usuario));
        Exitoso(cargo, "CrearCargo");

        Exitoso(await Send(mundo, new ActualizarCargo(cargo.Valor, 3.75m, usuario, "Ajuste 2026")),
            "ActualizarCargo");
        Assert.Equal(3.75m, await Db(mundo, async db =>
            (await db.Cargos.FindAsync(cargo.Valor))!.Monto));

        Exitoso(await Send(mundo, new DesactivarCargo(cargo.Valor, usuario)), "DesactivarCargo");
        Assert.False(await Db(mundo, async db =>
            (await db.Cargos.FindAsync(cargo.Valor))!.Activo));
    }

    [Fact]
    public async Task Journey_Feriado_DesactivarYReactivar_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("feriadotoggle");
        var usuario = mundo.Usuario;

        var feriado = await Send(mundo, new CrearFeriado("E2E Toggle",
            new DateOnly(2026, 11, 2), new DateOnly(2026, 11, 2), usuario));
        Exitoso(feriado, "CrearFeriado");

        Exitoso(await Send(mundo, new DesactivarFeriado(feriado.Valor, usuario)), "DesactivarFeriado");
        Assert.False(await Db(mundo, async db =>
            (await db.Feriados.FindAsync(feriado.Valor))!.Activo));

        Exitoso(await Send(mundo, new ReactivarFeriado(feriado.Valor, usuario)), "ReactivarFeriado");
        var vigente = await Db(mundo, async db =>
            (await db.Feriados.FindAsync(feriado.Valor))!);
        Assert.True(vigente.Activo);
        Assert.True(vigente.Contiene(new DateOnly(2026, 11, 2)));
    }

    [Fact]
    public async Task Journey_Admin_ProcesoProductoYUsuarios_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("adminmis");
        var usuario = mundo.Usuario;

        var proceso = await Send(mundo, new CrearProcesoProgramado("E2E Velador", "0 22 * * *", "Prueba", usuario));
        Exitoso(proceso, "CrearProcesoProgramado");
        var cronMalo = await Rejected(mundo.Boot, () => Send(mundo, new CrearProcesoProgramado("E2E Mal", "cada medianoche", null, usuario)), "Cron");
        Assert.False(cronMalo.EsExitoso, "Cron inválido debe rechazarse");

        Exitoso(await Send(mundo, new DefinirParametroProceso(proceso.Valor, "loanIds", "[1,2]", "Reproceso", usuario)),
            "DefinirParametroProceso");
        var ejecucion = await Send(mundo, new RegistrarEjecucionProceso(proceso.Valor, "{\"loanIds\":[1,2]}", usuario));
        Exitoso(ejecucion, "RegistrarEjecucionProceso");
        Exitoso(await Send(mundo, new FinalizarEjecucionProceso(ejecucion.Valor, true, null, usuario)),
            "FinalizarEjecucionProceso");
        Assert.Equal(EstadoEjecucion.Ok, await Db(mundo, async db =>
            (await db.EjecucionesProceso.FindAsync(ejecucion.Valor))!.Estado));

        var producto = await Send(mundo, new CrearProductoCredito("E2E Ajuste", 12m, 100m, 10000m, 24, usuario));
        Exitoso(producto, "CrearProductoCredito");
        Exitoso(await Send(mundo, new ActualizarProductoCredito(producto.Valor, 14m, 100m, 10000m, 24, usuario)),
            "ActualizarProductoCredito");
        Assert.Equal(14m, await Db(mundo, async db =>
            (await db.ProductosCredito.FindAsync(producto.Valor))!.TasaInteresAnual));

        var aporte = await Send(mundo, new SICAFIN.Application.Productos.Comandos.CrearProductoAporte(
            "E2E Aporte viejo", 10m, usuario));
        Exitoso(aporte, "CrearProductoAporte");
        Exitoso(await Send(mundo, new DesactivarProductoAporte(aporte.Valor, usuario, "Descontinuado")),
            "DesactivarProductoAporte");
        Assert.False(await Db(mundo, async db =>
            (await db.ProductosAporte.FindAsync(aporte.Valor))!.Activo));

        var usuarios = await Send(mundo, new ListarUsuarios());
        Exitoso(usuarios, "ListarUsuarios");
        Assert.Contains(usuarios.Valor, u => u.Codigo == "admin");
    }
}
