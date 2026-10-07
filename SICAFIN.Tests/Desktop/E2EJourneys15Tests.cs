using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Common;
using SICAFIN.Application.Creditos.Comandos;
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
/// Integración de journeys (parte 15): edición de cliente, subordinación y provisión.
/// </summary>
[Collection("BootstrapLifecycle")]
public sealed class E2EJourneys15Tests : E2EJourneyTest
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
        var dir = Path.Combine(Path.GetTempPath(), $"sicafin-e2e15-{nombre}-" + Guid.NewGuid().ToString("N"));
        return Own(Bootstrapper.Iniciar(["--environment", "Development"],
            rutaDbOverride: Path.Combine(dir, "e2e.db"),
            claveDbOverride: $"E2E15-{nombre}-local",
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
    public async Task Journey_Socio_EditarDatosYCiudad_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("editar-socio");
        var usuario = mundo.Usuario;

        Guid sucursalId = await Db(mundo, db => Task.FromResult(db.Sucursales.First().Id));
        var socio = await Send(mundo, new RegistrarCliente("1101010104", "Cedula", "Juan", "Perez",
            sucursalId, usuario));
        Exitoso(socio, "RegistrarCliente");
        Exitoso(await Send(mundo, new AprobarCliente(socio.Valor, usuario)), "AprobarCliente");

        Exitoso(await Send(mundo, new ActualizarCliente(socio.Valor, usuario, "Juan Carlos", "Perez Lopez",
            Calle: "Av. 6 de Diciembre", Ciudad: "Cuenca", Provincia: "Azuay", Telefono: "072800000")), "ActualizarCliente");

        var (nombres, ciudad) = await Db(mundo, async db =>
        {
            var c = await db.Clientes
                .Include(x => x.Direcciones)
                .SingleAsync(x => x.Id == socio.Valor);
            var domicilio = c.Direcciones.FirstOrDefault(d =>
                d.EsActiva && d.Tipo == SICAFIN.Domain.Clientes.TipoDireccion.Domicilio);
            return (c.NombreCompleto, domicilio?.Ciudad);
        });
        Assert.Equal("Juan Carlos Perez Lopez", nombres);
        Assert.Equal("Cuenca", ciudad);
    }

    [Fact]
    public async Task Journey_Organizacion_SubordinarSucursal_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("subordinar");
        var usuario = mundo.Usuario;

        var matriz = await Send(mundo, new CrearSucursal("E2E Matriz", "05", usuario));
        Exitoso(matriz, "CrearSucursalMatriz");
        var agencia = await Send(mundo, new CrearSucursal("E2E Agencia", "06", usuario));
        Exitoso(agencia, "CrearSucursalAgencia");

        Exitoso(await Send(mundo, new SubordinarSucursal(agencia.Valor, matriz.Valor, usuario)),
            "SubordinarSucursal");
        Assert.Equal(matriz.Valor, await Db(mundo, async db =>
            (await db.Sucursales.SingleAsync(s => s.Id == agencia.Valor)).PadreId));

        // Liberar la agencia (volver a raíz).
        Exitoso(await Send(mundo, new SubordinarSucursal(agencia.Valor, null, usuario)), "LiberarSucursal");
        Assert.Null(await Db(mundo, async db =>
            (await db.Sucursales.SingleAsync(s => s.Id == agencia.Valor)).PadreId));
    }

    [Fact]
    public async Task Journey_Provision_GeneraSobreCarteraEnMora_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("provision");
        var usuario = mundo.Usuario;

        Guid sucursalId = await Db(mundo, db => Task.FromResult(db.Sucursales.First().Id));
        var socio = await Send(mundo, new RegistrarCliente("1101010104", "Cedula", "E2E", "Prov", sucursalId, usuario));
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
        var turno = await Send(mundo, new AbrirTurno(cajaId, personalId, 20000m, usuario));
        Exitoso(turno, "AbrirTurno");
        var solicitud = await Send(mundo, new SolicitarCredito(socio.Valor, productoId, 1200m, 12, usuario));
        Exitoso(solicitud, "SolicitarCredito");
        var creditoId = solicitud.Valor;
        Exitoso(await Send(mundo, new AprobarCredito(creditoId, usuario)), "AprobarCredito");
        Exitoso(await Send(mundo, new DesembolsarCredito(creditoId, efectivoId, usuario, turno.Valor)),
            "DesembolsarCredito");

        await Db(mundo, async db =>
        {
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE CuotaCredito SET Vencimiento = '2026-08-04' WHERE CreditoId = {0} AND Numero <= 3",
                creditoId);
            return 0;
        });

        var canasta = await Send(mundo, new CrearCanastaMora("E2E", "E2E Mora", 1, null, usuario));
        Exitoso(canasta, "CrearCanastaMora");
        Exitoso(await Send(mundo, new CrearRangoMora("E2EP", "De 31 a 90", 31, 90, 20m, canasta.Valor, usuario)),
            "CrearRangoMora");

        // Etiqueta de mora primero: la provisión usa el peldaño vigente.
        var mora = await Send(mundo, new CalificarMoraDiaria(usuario));
        Exitoso(mora, "CalificarMoraDiaria");

        // El seed trae provisiones en 0: se fija la del peldaño vigente (B1).
        Guid rangoB1 = await Db(mundo, async db =>
            (await db.RangosMora.SingleAsync(r => r.Codigo == "B1")).Id);
        Exitoso(await Send(mundo, new ActualizarProvisionRango(rangoB1, 5m, usuario)),
            "ActualizarProvisionRango");

        var provision = await Send(mundo, new GenerarProvisionMensual(2026, 10, usuario));
        Exitoso(provision, "GenerarProvisionMensual");
        Assert.Equal(1, provision.Valor);
        var guardada = await Db(mundo, db => db.ProvisionesCartera.SingleAsync(p => p.CreditoId == creditoId));
        Assert.Equal(2026, guardada.Anio);
        Assert.Equal(10, guardada.Mes);
        Assert.Equal("B1", guardada.RangoCodigo);
        Assert.Equal(60m, guardada.Monto);
        // El rechazo se registra en la bitácora; provisiones y movimientos financieros se conservan.
        var corridasAntes = await Db(mundo, db => db.EjecucionesProceso.CountAsync());
        await Rejected(mundo.Boot, () => Send(mundo,
            new GenerarProvisionMensual(2026, 10, usuario)), "ya fue generada", "ProcesosProgramados", "EjecucionesProceso");
        Assert.Equal(corridasAntes + 1, await Db(mundo, db => db.EjecucionesProceso.CountAsync()));
        Assert.True(await Db(mundo, db => db.EjecucionesProceso.AnyAsync(e =>
            e.Estado == SICAFIN.Domain.Catalogos.EstadoEjecucion.Fallo && e.Error != null)));
    }
}
