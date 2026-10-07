using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Common;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Desktop.Bootstrap;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Seguridad;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Personal;
using SICAFIN.Domain.Seguridad;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Tests.Desktop;

/// <summary>
/// Integración de journeys (parte 12): sucursal, rol a medida e interés individual.
/// </summary>
[Collection("BootstrapLifecycle")]
public sealed class E2EJourneys12Tests : E2EJourneyTest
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
        var dir = Path.Combine(Path.GetTempPath(), $"sicafin-e2e12-{nombre}-" + Guid.NewGuid().ToString("N"));
        return Own(Bootstrapper.Iniciar(["--environment", "Development"],
            rutaDbOverride: Path.Combine(dir, "e2e.db"),
            claveDbOverride: $"E2E12-{nombre}-local",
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
    public async Task Journey_Organizacion_CrearSucursal_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("sucursal");
        var usuario = mundo.Usuario;

        var sucursal = await Send(mundo, new CrearSucursal("E2E Norte", "05", usuario,
            Ciudad: "Ibarra", Provincia: "Imbabura"));
        Exitoso(sucursal, "CrearSucursal");

        var (nombre, codigo) = await Db(mundo, async db =>
        {
            var s = await db.Sucursales.SingleAsync(x => x.Id == sucursal.Valor);
            return (s.Nombre, s.Codigo);
        });
        Assert.Equal("E2E Norte", nombre);
        Assert.Equal("05", codigo);
    }

    [Fact]
    public async Task Journey_Seguridad_RolAMedidaConPermisosExactos_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("rol");
        var admin = mundo.Usuario;

        var rol = await Send(mundo, new CrearRol("E2E Cajero", "Solo ventanilla",
            [Permisos.ClientesConsultar, Permisos.AhorrosOperar], admin));
        Exitoso(rol, "CrearRol");

        Guid rolAdminId = await Db(mundo, db =>
            Task.FromResult(db.Roles.First(r => r.Nombre == "Administrador").Id));
        var creado = await Send(mundo, new RegistrarUsuario("e2ecajero", "E2E Cajero",
            "E2E-Cajero1!", rolAdminId, admin));
        Exitoso(creado, "RegistrarUsuario");

        Exitoso(await Send(mundo, new AsignarRol(creado.Valor, rol.Valor, admin)), "AsignarRol");

        // El login refleja exactamente los permisos del nuevo rol.
        SesionDto? dto;
        using (var scope = mundo.Boot.Services.CreateScope())
        {
            var vm = new LoginViewModel(
                scope.ServiceProvider.GetRequiredService<IMediator>(),
                scope.ServiceProvider.GetRequiredService<SesionActual>())
            { CodigoCajero = "e2ecajero", Password = "E2E-Cajero1!" };
            dto = null;
            vm.LoginSucceeded += d => dto = d;
            await vm.LoginCommand.ExecuteAsync(null);
        }
        Assert.NotNull(dto);
        Assert.Equal(new[] { Permisos.ClientesConsultar, Permisos.AhorrosOperar }.Order(), dto!.Permisos.Order());
        using var restricted = mundo.Boot.Services.CreateScope();
        restricted.ServiceProvider.GetRequiredService<SesionActual>().Iniciar(dto);
        var denied = await Rejected(mundo.Boot, () => restricted.ServiceProvider.GetRequiredService<IMediator>().Send(
            new SICAFIN.Application.Creditos.Comandos.AprobarCredito(Guid.NewGuid(), dto.Codigo)), Permisos.CreditosAprobar);
        Assert.Contains(denied.Errores, e => e.Codigo == "FORBIDDEN");
    }

    [Fact]
    public async Task Journey_Ahorro_CapitalizarInteresIndividual_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("capitalizar");
        var usuario = mundo.Usuario;

        var producto = await Send(mundo, new CrearProductoAhorro("E2E Vista", "Vista", 12m, usuario));
        Exitoso(producto, "CrearProductoAhorro");

        Guid sucursalId = await Db(mundo, db => Task.FromResult(db.Sucursales.First().Id));
        var socio = await Send(mundo, new RegistrarCliente("1101010104", "Cedula", "E2E", "Capital", sucursalId, usuario));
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

        var cuenta = await Send(mundo, new AbrirCuentaAhorro(socio.Valor, producto.Valor, usuario,
            DepositoInicial: 1200m, MedioPagoId: efectivoId, TurnoId: turno.Valor));
        Exitoso(cuenta, "AbrirCuentaAhorro");

        await Db(mundo, async db =>
        {
            var c = await db.CuentasAhorro.SingleAsync(x => x.Id == cuenta.Valor);
            db.Entry(c).Property(x => x.FechaApertura).CurrentValue = new DateOnly(2026, 9, 3);
            db.Entry(c).Property(x => x.FechaUltimoInteres).CurrentValue = new DateOnly(2026, 9, 3);
            await db.SaveChangesAsync();
            return 0;
        });

        var interes = await Send(mundo, new CapitalizarInteresConRetencion(cuenta.Valor, 30, usuario));
        Exitoso(interes, "CapitalizarInteresConRetencion");
        Assert.Equal(11.60m, interes.Valor);

        Assert.Equal(1211.60m, await Db(mundo, async db =>
            (await db.CuentasAhorro.SingleAsync(x => x.Id == cuenta.Valor)).Saldo));
    }
}
