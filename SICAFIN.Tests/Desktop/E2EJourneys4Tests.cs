using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Common;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Desktop.Bootstrap;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Seguridad;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Productos;
using SICAFIN.Domain.Personal;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Tests.Desktop;

/// <summary>
/// Integración de journeys (parte 4): seguridad, cierre de ahorro y reverso de pago.
/// Si algo está mal conectado, estos journeys lo evidencian y se corrige aquí.
/// </summary>
[Collection("BootstrapLifecycle")]
public sealed class E2EJourneys4Tests : E2EJourneyTest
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
        var dir = Path.Combine(Path.GetTempPath(), $"sicafin-e2e4-{nombre}-" + Guid.NewGuid().ToString("N"));
        return Own(Bootstrapper.Iniciar(["--environment", "Development"],
            rutaDbOverride: Path.Combine(dir, "e2e.db"),
            claveDbOverride: $"E2E4-{nombre}-local",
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

    private static async Task<SesionDto?> IntentarLoginAsync(Mundo mundo, string codigo, string clave)
    {
        using var scope = mundo.Boot.Services.CreateScope();
        var vm = new LoginViewModel(
            scope.ServiceProvider.GetRequiredService<IMediator>(),
            scope.ServiceProvider.GetRequiredService<SesionActual>())
        { CodigoCajero = codigo, Password = clave };
        SesionDto? dto = null;
        vm.LoginSucceeded += d => dto = d;
        await vm.LoginCommand.ExecuteAsync(null);
        return (dto, vm.ErrorMessage) switch { (not null, _) => dto, _ => null };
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
    public async Task Journey_Seguridad_UsuarioClaveBloqueo_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("seguridad");
        var admin = mundo.Usuario;

        Guid rolId = await Db(mundo, db => Task.FromResult(db.Roles.First(r => r.Nombre == "Administrador").Id));
        var creado = await Send(mundo, new RegistrarUsuario("e2ecajero", "E2E Cajero", "E2E-Cajero1!", rolId, admin));
        Exitoso(creado, "RegistrarUsuario");

        // Login con la clave inicial.
        Assert.NotNull(await IntentarLoginAsync(mundo, "e2ecajero", "E2E-Cajero1!"));

        // Cambio de clave: la vieja muere, la nueva entra.
        Exitoso(await Send(mundo, new CambiarClave(creado.Valor, "E2E-Cajero1!", "E2E-Nueva2!")), "CambiarClave");
        Assert.Null(await IntentarLoginAsync(mundo, "e2ecajero", "E2E-Cajero1!"));
        Assert.NotNull(await IntentarLoginAsync(mundo, "e2ecajero", "E2E-Nueva2!"));

        // Bloqueo: ni la clave buena entra; desbloqueo restaura.
        Exitoso(await Send(mundo, new BloquearUsuario(creado.Valor, admin, "E2E prueba")), "BloquearUsuario");
        Assert.Null(await IntentarLoginAsync(mundo, "e2ecajero", "E2E-Nueva2!"));
        Exitoso(await Send(mundo, new DesbloquearUsuario(creado.Valor, admin)), "DesbloquearUsuario");
        Assert.NotNull(await IntentarLoginAsync(mundo, "e2ecajero", "E2E-Nueva2!"));
    }

    [Fact]
    public async Task Journey_Ahorro_RetiroTotalYCierre_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("cierre-ahorro");
        var usuario = mundo.Usuario;

        var producto = await Send(mundo, new CrearProductoAhorro("E2E Vista", "Vista", 2.5m, usuario));
        Exitoso(producto, "CrearProductoAhorro");

        Guid sucursalId = await Db(mundo, db => Task.FromResult(db.Sucursales.First().Id));
        var socio = await Send(mundo, new RegistrarCliente("1101010104", "Cedula", "E2E", "Cierre", sucursalId, usuario));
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
        var turno = await Send(mundo, new AbrirTurno(cajaId, personalId, 5000m, usuario));
        Exitoso(turno, "AbrirTurno");
        Guid efectivoId = await Db(mundo, db => Task.FromResult(db.MediosPago.First(m => m.EsEfectivo).Id));

        var cuenta = await Send(mundo, new AbrirCuentaAhorro(socio.Valor, producto.Valor, usuario,
            DepositoInicial: 300m, MedioPagoId: efectivoId, TurnoId: turno.Valor));
        Exitoso(cuenta, "AbrirCuentaAhorro");

        // Con saldo no se puede cerrar (regla de dominio visible punta a punta).
        var cierrePrematuro = await Rejected(mundo.Boot, () => Send(mundo, new CerrarCuentaAhorro(cuenta.Valor, usuario)), "saldo");
        Assert.False(cierrePrematuro.EsExitoso);

        Exitoso(await Send(mundo, new RetirarAhorro(cuenta.Valor, 300m, efectivoId, usuario, TurnoId: turno.Valor)),
            "RetirarAhorro");
        Exitoso(await Send(mundo, new CerrarCuentaAhorro(cuenta.Valor, usuario)), "CerrarCuentaAhorro");

        Assert.Equal(EstadoCuentaAhorro.Cerrada,
            await Db(mundo, async db => (await db.CuentasAhorro.SingleAsync(c => c.Id == cuenta.Valor)).Estado));
    }

    [Fact]
    public async Task Journey_Credito_PagarYReversar_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("reverso");
        var usuario = mundo.Usuario;

        Guid sucursalId, productoId, cajaId, personalId, efectivoId;
        using (var scope = mundo.Boot.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SicafinDbContext>();
            sucursalId = db.Sucursales.First().Id;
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

        var socio = await Send(mundo, new RegistrarCliente("1710034065", "Cedula", "E2E", "Reverso", sucursalId, usuario));
        Exitoso(socio, "RegistrarCliente");
        Exitoso(await Send(mundo, new AprobarCliente(socio.Valor, usuario)), "AprobarCliente");
        var turno = await Send(mundo, new AbrirTurno(cajaId, personalId, 10000m, usuario));
        Exitoso(turno, "AbrirTurno");

        var solicitud = await Send(mundo, new SolicitarCredito(socio.Valor, productoId, 1200m, 12, usuario));
        Exitoso(solicitud, "SolicitarCredito");
        var creditoId = solicitud.Valor;
        Exitoso(await Send(mundo, new AprobarCredito(creditoId, usuario)), "AprobarCredito");
        Exitoso(await Send(mundo, new DesembolsarCredito(creditoId, efectivoId, usuario, turno.Valor)), "Desembolsar");
        Exitoso(await Send(mundo, new PagarCuota(creditoId, 100m, efectivoId, usuario, turno.Valor)), "PagarCuota");

        var pagado = (await Send(mundo, new ObtenerCredito(creditoId))).Valor;
        Assert.Equal(1112m, pagado.SaldoCapital);

        Exitoso(await Send(mundo, new ReversarPagoCredito(creditoId, "E2E cobro duplicado", usuario, turno.Valor)),
            "ReversarPagoCredito");

        var revertido = (await Send(mundo, new ObtenerCredito(creditoId))).Valor;
        Assert.Equal(1200m, revertido.SaldoCapital);
        Assert.Equal(1, revertido.ProximaCuota!.Numero);
    }
}
