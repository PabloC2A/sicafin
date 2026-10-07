using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Desktop.Bootstrap;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Seguridad;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Personal;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Tests.Desktop;

/// <summary>
/// Integración de journeys (parte 23): garante por comando, rechazo de reestructura y
/// operativa contable (período, mapeos, desactivar cuenta).
/// </summary>
[Collection("BootstrapLifecycle")]
public sealed class E2EJourneys23Tests : E2EJourneyTest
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
        var dir = Path.Combine(Path.GetTempPath(), $"sicafin-e2e23-{nombre}-" + Guid.NewGuid().ToString("N"));
        return Own(Bootstrapper.Iniciar(["--environment", "Development"],
            rutaDbOverride: Path.Combine(dir, "e2e.db"),
            claveDbOverride: $"E2E23-{nombre}-local",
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

    private static async Task<(Guid SocioId, Guid CreditoId)> SocioConCreditoActivoAsync(
        Mundo mundo, string docTitular, string docGarante)
    {
        var usuario = mundo.Usuario;
        Guid sucursalId = await Db(mundo, db => Task.FromResult(db.Sucursales.First().Id));
        var socio = await Send(mundo, new RegistrarCliente(docTitular, "Cedula", "E2E", "Titular", sucursalId, usuario));
        Exitoso(socio, "RegistrarCliente");
        Exitoso(await Send(mundo, new AprobarCliente(socio.Valor, usuario)), "AprobarCliente");
        var garante = await Send(mundo, new RegistrarCliente(docGarante, "Cedula", "E2E", "Garante", sucursalId, usuario));
        Exitoso(garante, "RegistrarCliente(garante)");
        Exitoso(await Send(mundo, new AprobarCliente(garante.Valor, usuario)), "AprobarCliente(garante)");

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
        Exitoso(await Send(mundo, new AprobarCredito(solicitud.Valor, usuario)), "AprobarCredito");
        var turno = await Send(mundo, new AbrirTurno(cajaId, personalId, 20000m, usuario));
        Exitoso(turno, "AbrirTurno");
        Exitoso(await Send(mundo, new DesembolsarCredito(solicitud.Valor, efectivoId, usuario, turno.Valor)),
            "DesembolsarCredito");
        return (socio.Valor, solicitud.Valor);
    }

    [Fact]
    public async Task Journey_Garante_PorComandoVisibleEnLectura_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("garantecmd");
        var usuario = mundo.Usuario;

        Guid sucursalId = await Db(mundo, db => Task.FromResult(db.Sucursales.First().Id));
        var titular = await Send(mundo, new RegistrarCliente("1101010112", "Cedula", "E2E", "Titular", sucursalId, usuario));
        Exitoso(titular, "RegistrarCliente");
        Exitoso(await Send(mundo, new AprobarCliente(titular.Valor, usuario)), "AprobarCliente");
        var fiador = await Send(mundo, new RegistrarCliente("1701234575", "Cedula", "E2E", "Fiador", sucursalId, usuario));
        Exitoso(fiador, "RegistrarCliente(fiador)");
        Exitoso(await Send(mundo, new AprobarCliente(fiador.Valor, usuario)), "AprobarCliente(fiador)");

        Guid productoId = await Db(mundo, async db =>
        {
            var prod = SICAFIN.Domain.Productos.ProductoCredito.Crear("E2E", 12m, 100m, 10000m, 24, 24m, true);
            db.ProductosCredito.Add(prod);
            await db.SaveChangesAsync();
            return prod.Id;
        });
        var solicitud = await Send(mundo, new SolicitarCredito(titular.Valor, productoId, 1200m, 12, usuario));
        Exitoso(solicitud, "SolicitarCredito");

        Exitoso(await Send(mundo, new AgregarGarante(solicitud.Valor, fiador.Valor, 1200m, usuario)),
            "AgregarGarante");
        Exitoso(await Send(mundo, new AgregarGarantia(solicitud.Valor, "E2E Terreno", 5000m, usuario)),
            "AgregarGarantia");

        var detalle = await Send(mundo, new ObtenerCredito(solicitud.Valor));
        Exitoso(detalle, "ObtenerCredito");
        Assert.NotEmpty(detalle.Valor.Garantes);
        Assert.NotEmpty(detalle.Valor.Garantias);
        Assert.Equal(5000m, detalle.Valor.Garantias.Single().ValorDeclarado);
    }

    [Fact]
    public async Task Journey_Reestructura_RechazarBloqueaAprobacion_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("rechazo");
        var usuario = mundo.Usuario;

        var (_, creditoId) = await SocioConCreditoActivoAsync(mundo, "1002003000", "1710034073");
        var reest = await Send(mundo, new SolicitarReestructura(creditoId, TipoReestructura.ExtensionPlazo,
            6, 0, null, "Alivio", usuario));
        Exitoso(reest, "SolicitarReestructura");

        Exitoso(await Send(mundo, new RechazarReestructura(reest.Valor, "Sin sustento", usuario)),
            "RechazarReestructura");
        Assert.Equal(EstadoSolicitudReestructura.Rechazada,
            await Db(mundo, async db =>
                (await db.SolicitudesReestructura.FindAsync(reest.Valor))!.Estado));

        var aprobar = await Rejected(mundo.Boot, () => Send(mundo, new AprobarReestructura(reest.Valor, usuario)), "pendientes");
        Assert.False(aprobar.EsExitoso, "Rechazada no debe aprobarse");
    }

    [Fact]
    public async Task Journey_Contabilidad_PeriodoMapeosYDesactivar_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("contops");
        var usuario = mundo.Usuario;

        var apertura = await Send(mundo, new AbrirPeriodo(2026, 11, usuario));
        Exitoso(apertura, "AbrirPeriodo");
        Assert.True(await Db(mundo, db =>
            db.PeriodosContables.AnyAsync(p => p.Anio == 2026 && p.Mes == 11 && p.Abierto)));
        var reapertura = await Send(mundo, new AbrirPeriodo(2026, 11, usuario));
        Exitoso(reapertura, "AbrirPeriodo(idempotente)");
        Assert.Equal(apertura.Valor, reapertura.Valor);

        Exitoso(await Send(mundo, new CrearCuentaContable("7", "E2E Clase", false, usuario)), "Cuenta(7)");
        Exitoso(await Send(mundo, new CrearCuentaContable("7.9", "E2E Grupo", false, usuario)), "Cuenta(7.9)");
        Exitoso(await Send(mundo, new CrearCuentaContable("7.9.01", "E2E Debe", true, usuario)), "Cuenta(7.9.01)");
        Exitoso(await Send(mundo, new CrearCuentaContable("7.9.02", "E2E Haber", true, usuario)), "Cuenta(7.9.02)");

        Guid productoId = await Db(mundo, async db =>
        {
            var prod = SICAFIN.Domain.Productos.ProductoCredito.Crear("E2E", 12m, 100m, 10000m, 24, 24m, false);
            db.ProductosCredito.Add(prod);
            await db.SaveChangesAsync();
            return prod.Id;
        });
        Exitoso(await Send(mundo, new CrearMapeoContable(productoId, "DESEMBOLSO", "7.9.01", "7.9.02", "E2E", usuario)),
            "CrearMapeoContable");
        Guid medioId = (await Send(mundo,
            new SICAFIN.Application.Catalogos.Comandos.CrearMedioPago("E2E Vale", false, usuario))).Valor;
        Exitoso(await Send(mundo, new CrearMapeoMedioPago(medioId, "7.9.01", usuario)), "CrearMapeoMedioPago");
        var mapeoInvalido = await Rejected(mundo.Boot, () => Send(mundo, new CrearMapeoMedioPago(medioId, "9.9.99", usuario)), "no encontrado");
        Assert.False(mapeoInvalido.EsExitoso, "Cuenta inexistente debe rechazarse");

        Exitoso(await Send(mundo, new CrearCuentaContable("7.8", "E2E Sin uso", false, usuario)), "Cuenta(7.8)");
        Exitoso(await Send(mundo, new DesactivarCuentaContable("7.8", usuario)), "DesactivarCuentaContable");
        Assert.False(await Db(mundo, async db =>
            (await db.CuentasContables.SingleAsync(c => c.Codigo == "7.8")).Activa));
    }
}
