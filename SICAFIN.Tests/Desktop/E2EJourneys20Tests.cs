using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Common;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Application.Seguridad.Comandos;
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
/// Integración de journeys (parte 20): pausa de mora, reactivación de socio y desactivación de rol.
/// </summary>
[Collection("BootstrapLifecycle")]
public sealed class E2EJourneys20Tests : E2EJourneyTest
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
        var dir = Path.Combine(Path.GetTempPath(), $"sicafin-e2e20-{nombre}-" + Guid.NewGuid().ToString("N"));
        return Own(Bootstrapper.Iniciar(["--environment", "Development"],
            rutaDbOverride: Path.Combine(dir, "e2e.db"),
            claveDbOverride: $"E2E20-{nombre}-local",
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
    public async Task Journey_Mora_PausarCongelaCalificacion_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("pausa");
        var usuario = mundo.Usuario;

        Guid sucursalId = await Db(mundo, db => Task.FromResult(db.Sucursales.First().Id));
        var socio = await Send(mundo, new RegistrarCliente("1101010112", "Cedula", "E2E", "Pausa", sucursalId, usuario));
        Exitoso(socio, "RegistrarCliente");
        Exitoso(await Send(mundo, new AprobarCliente(socio.Valor, usuario)), "AprobarCliente");

        Guid productoId, cajaId, personalId, efectivoId;
        using (var scope = mundo.Boot.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SicafinDbContext>();
            var prod = SICAFIN.Domain.Productos.ProductoCredito.Crear("E2E", 12m, 100m, 10000m, 24, 24m, false);
            var caja = Caja.Crear("E2E", sucursalId);
            var personal = Personal.Crear("E2E", "Cajero", "1710034065", "0999999999", sucursalId, false);
            db.ProductosCredito.Add(prod);
            db.Cajas.Add(caja);
            db.Personal.Add(personal);
            await db.SaveChangesAsync();
            productoId = prod.Id; cajaId = caja.Id; personalId = personal.Id;
            efectivoId = db.MediosPago.First(m => m.EsEfectivo).Id;
        }
        var solicitud = await Send(mundo, new SolicitarCredito(socio.Valor, productoId, 1200m, 12, usuario));
        Exitoso(solicitud, "SolicitarCredito");
        var creditoId = solicitud.Valor;
        Exitoso(await Send(mundo, new AprobarCredito(creditoId, usuario)), "AprobarCredito");
        var turno = await Send(mundo, new AbrirTurno(cajaId, personalId, 20000m, usuario));
        Exitoso(turno, "AbrirTurno");
        Exitoso(await Send(mundo, new DesembolsarCredito(creditoId, efectivoId, usuario, turno.Valor)),
            "DesembolsarCredito");

        await Db(mundo, async db =>
        {
            await db.Database.ExecuteSqlRawAsync("UPDATE CuotaCredito SET Vencimiento = '2026-08-04' WHERE CreditoId = {0} AND Numero = 1", creditoId);
            return 0;
        });
        var primera = await Send(mundo, new CalificarMoraDiaria(usuario));
        Exitoso(primera, "Calificar antes de pausa");
        Assert.Equal(1, primera.Valor);
        var etiquetaInicial = await Db(mundo, db => db.EtiquetasMora.SingleAsync(e => e.CreditoId == creditoId));
        Assert.Equal(60, etiquetaInicial.DiasMora);

        var pausa = await Send(mundo, new RegistrarPausaMora(creditoId,
            new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 10), "Calamidad doméstica", usuario));
        Exitoso(pausa, "RegistrarPausaMora");

        var guardada = await Db(mundo, db => db.PausasMora.SingleAsync(p => p.Id == pausa.Valor));
        Assert.Equal(creditoId, guardada.CreditoId);
        Assert.Equal(new DateOnly(2026, 10, 1), guardada.Desde);
        await Db(mundo, async db =>
        {
            await db.Database.ExecuteSqlRawAsync("UPDATE CuotaCredito SET Vencimiento = '2026-07-04' WHERE CreditoId = {0} AND Numero = 1", creditoId);
            return 0;
        });
        var pausada = await Send(mundo, new CalificarMoraDiaria(usuario));
        Exitoso(pausada, "Calificar durante pausa");
        Assert.Equal(0, pausada.Valor);
        var congelada = await Db(mundo, db => db.EtiquetasMora.SingleAsync(e => e.CreditoId == creditoId));
        Assert.Equal(etiquetaInicial.RangoCodigo, congelada.RangoCodigo);
        Assert.Equal(etiquetaInicial.DiasMora, congelada.DiasMora);

        var invertida = await Rejected(mundo.Boot, () => Send(mundo, new RegistrarPausaMora(creditoId,
            new DateOnly(2026, 10, 10), new DateOnly(2026, 10, 1), "Rango inválido", usuario)), "anterior");
        Assert.False(invertida.EsExitoso, "Fin anterior al inicio debe rechazarse");
    }

    [Fact]
    public async Task Journey_Socio_SuspenderYReactivar_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("reactivar");
        var usuario = mundo.Usuario;

        Guid sucursalId = await Db(mundo, db => Task.FromResult(db.Sucursales.First().Id));
        var socio = await Send(mundo, new RegistrarCliente("1701234575", "Cedula", "E2E", "Reactivar", sucursalId, usuario));
        Exitoso(socio, "RegistrarCliente");
        Exitoso(await Send(mundo, new AprobarCliente(socio.Valor, usuario)), "AprobarCliente");

        Exitoso(await Send(mundo, new SuspenderCliente(socio.Valor, usuario, "Viaje largo")), "SuspenderCliente");
        Assert.Equal(EstadoCliente.Suspendido,
            await Db(mundo, async db => (await db.Clientes.FindAsync(socio.Valor))!.Estado));

        Exitoso(await Send(mundo, new ReactivarCliente(socio.Valor, usuario, "Retornó")), "ReactivarCliente");
        Assert.Equal(EstadoCliente.Activo,
            await Db(mundo, async db => (await db.Clientes.FindAsync(socio.Valor))!.Estado));
    }

    [Fact]
    public async Task Journey_Rol_DesactivarBloqueaAccesos_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("roloff");
        var admin = mundo.Usuario;

        var rol = await Send(mundo, new CrearRol("E2E Solo lectura", "Rol de prueba",
            [SICAFIN.Domain.Seguridad.Permisos.ClientesConsultar], admin));
        Exitoso(rol, "CrearRol");
        var cajero = await Send(mundo, new RegistrarUsuario("e2e.lector", "E2E Lector", "Lec12345*", rol.Valor, admin));
        Exitoso(cajero, "RegistrarUsuario");

        var loginOk = await Send(mundo, new AutenticarUsuario("e2e.lector", "Lec12345*"));
        Exitoso(loginOk, "AutenticarUsuario(rol activo)");

        Guid rolAdminId = await Db(mundo, db =>
            Task.FromResult(db.Roles.First(r => r.Nombre == "Administrador").Id));

        var desactivarConGente = await Rejected(mundo.Boot, () => Send(mundo, new DesactivarRol(rol.Valor, admin)), "asignados");
        Assert.False(desactivarConGente.EsExitoso, "Con usuarios asignados no debe desactivarse");
        Assert.Contains(desactivarConGente.Errores, e => e.Mensaje.Contains("asignados"));

        Exitoso(await Send(mundo, new AsignarRol(cajero.Valor, rolAdminId, admin)), "AsignarRol(admin)");
        Exitoso(await Send(mundo, new DesactivarRol(rol.Valor, admin)), "DesactivarRol");
        Assert.False(await Db(mundo, async db => (await db.Roles.FindAsync(rol.Valor))!.Activo));

        var conRolMuerto = await Rejected(mundo.Boot, () => Send(mundo, new RegistrarUsuario("e2e.huerfano", "E2E Huérfano", "Hue12345*", rol.Valor, admin)), "no está activo");
        Assert.False(conRolMuerto.EsExitoso, "No debe crearse usuario con rol inactivo");
        var asignarMuerto = await Rejected(mundo.Boot, () => Send(mundo, new AsignarRol(cajero.Valor, rol.Valor, admin)), "no está activo");
        Assert.False(asignarMuerto.EsExitoso, "No debe asignarse un rol inactivo");
    }
}
