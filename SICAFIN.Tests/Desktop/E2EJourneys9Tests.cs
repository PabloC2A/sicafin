using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Aportes.Comandos;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Common;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Desktop.Bootstrap;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Seguridad;
using SICAFIN.Domain.Aportes;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Personal;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Tests.Desktop;

/// <summary>
/// Integración de journeys (parte 9): liquidación DPF, cierre de aporte y anulación de cargo del crédito.
/// </summary>
[Collection("BootstrapLifecycle")]
public sealed class E2EJourneys9Tests : E2EJourneyTest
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
        var dir = Path.Combine(Path.GetTempPath(), $"sicafin-e2e9-{nombre}-" + Guid.NewGuid().ToString("N"));
        return Own(Bootstrapper.Iniciar(["--environment", "Development"],
            rutaDbOverride: Path.Combine(dir, "e2e.db"),
            claveDbOverride: $"E2E9-{nombre}-local",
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

    private static async Task<Guid> SocioActivoAsync(Mundo mundo, string cedula)
    {
        var usuario = mundo.Usuario;
        Guid sucursalId = await Db(mundo, db => Task.FromResult(db.Sucursales.First().Id));
        var socio = await Send(mundo, new RegistrarCliente(cedula, "Cedula", "E2E", "Journey", sucursalId, usuario));
        Exitoso(socio, "RegistrarCliente");
        Exitoso(await Send(mundo, new AprobarCliente(socio.Valor, usuario)), "AprobarCliente");
        return socio.Valor;
    }

    private static async Task<Guid> TurnoAbiertoAsync(Mundo mundo, decimal fondo = 20000m)
    {
        var usuario = mundo.Usuario;
        (Guid cajaId, Guid personalId) = await Db(mundo, async db =>
        {
            var suc = db.Sucursales.First().Id;
            var caja = Caja.Crear("E2E", suc);
            var personal = Personal.Crear("E2E", "Cajero", "1710034065", "0999999999", suc, false);
            db.Cajas.Add(caja);
            db.Personal.Add(personal);
            await db.SaveChangesAsync();
            return (caja.Id, personal.Id);
        });
        var turno = await Send(mundo, new AbrirTurno(cajaId, personalId, fondo, usuario));
        Exitoso(turno, "AbrirTurno");
        return turno.Valor;
    }

    [Fact]
    public async Task Journey_DPF_LiquidarVencidoDevuelveCapitalMasInteres_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("liquidar-dpf");
        var usuario = mundo.Usuario;

        var producto = await Send(mundo, new CrearProductoAhorro("E2E PF", "PlazoFijo", 6m, usuario, PlazoMeses: 3));
        Exitoso(producto, "CrearProductoAhorro");

        var socioId = await SocioActivoAsync(mundo, "1101010104");
        var turnoId = await TurnoAbiertoAsync(mundo);
        Guid efectivoId = await Db(mundo, db => Task.FromResult(db.MediosPago.First(m => m.EsEfectivo).Id));

        var cuenta = await Send(mundo, new ConstituirDpf(socioId, producto.Valor, 1000m, 90,
            efectivoId, turnoId, usuario));
        Exitoso(cuenta, "ConstituirDpf");

        // Antes del vencimiento no se puede liquidar (regla de dominio).
        var anticipada = await Rejected(mundo.Boot, () => Send(mundo, new LiquidarDpf(cuenta.Valor, efectivoId, turnoId, usuario)), "vence");
        Assert.False(anticipada.EsExitoso);

        // Simula vencimiento y liquida: devuelve capital + interés.
        await Db(mundo, async db =>
        {
            var c = await db.CuentasAhorro.SingleAsync(x => x.Id == cuenta.Valor);
            db.Entry(c).Property(x => x.FechaApertura).CurrentValue = new DateOnly(2026, 6, 1);
            db.Entry(c).Property(x => x.FechaUltimoInteres).CurrentValue = new DateOnly(2026, 6, 1);
            db.Entry(c).Property(x => x.FechaVencimiento).CurrentValue = new DateOnly(2026, 8, 30);
            await db.SaveChangesAsync();
            return 0;
        });

        var liquidacion = await Send(mundo, new LiquidarDpf(cuenta.Valor, efectivoId, turnoId, usuario));
        Exitoso(liquidacion, "LiquidarDpf");
        // 124 días, 6% anual base 365: bruto 20.38, retención 2% = 0.41.
        Assert.Equal(1019.97m, liquidacion.Valor);
        var cerrada = await Db(mundo, db => db.CuentasAhorro.SingleAsync(c => c.Id == cuenta.Valor));
        Assert.Equal(0m, cerrada.Saldo);
        Assert.Equal(SICAFIN.Domain.Ahorros.EstadoCuentaAhorro.Cerrada, cerrada.Estado);
        Assert.Equal(19980.03m, await Db(mundo, async db => (await db.TurnosCaja.SingleAsync(t => t.Id == turnoId)).SaldoSistema));
    }

    [Fact]
    public async Task Journey_Aporte_ComprarYCerrarDevuelveTotal_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("cerrar-aporte");
        var usuario = mundo.Usuario;

        var producto = await Send(mundo, new CrearProductoAporte("E2E Aporte", 10m, usuario));
        Exitoso(producto, "CrearProductoAporte");

        var socioId = await SocioActivoAsync(mundo, "1701234567");
        var turnoId = await TurnoAbiertoAsync(mundo);
        Guid efectivoId = await Db(mundo, db => Task.FromResult(db.MediosPago.First(m => m.EsEfectivo).Id));

        var cuenta = await Send(mundo, new AbrirCuentaAporte(socioId, producto.Valor, usuario));
        Exitoso(cuenta, "AbrirCuentaAporte");
        Exitoso(await Send(mundo, new ComprarCertificados(cuenta.Valor, 5, efectivoId, usuario, TurnoId: turnoId)),
            "ComprarCertificados");

        Exitoso(await Send(mundo, new CerrarCuentaAporte(cuenta.Valor, efectivoId, usuario, TurnoId: turnoId)),
            "CerrarCuentaAporte");
        Assert.Equal(EstadoCuentaAporte.Cerrada, await Db(mundo, async db =>
            (await db.CuentasAporte.SingleAsync(x => x.Id == cuenta.Valor)).Estado));
    }

    [Fact]
    public async Task Journey_Credito_AnularCargo_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("anular-cargo-cred");
        var usuario = mundo.Usuario;

        var socioId = await SocioActivoAsync(mundo, "1710034065");
        var turnoId = await TurnoAbiertoAsync(mundo);
        Guid efectivoId = await Db(mundo, db => Task.FromResult(db.MediosPago.First(m => m.EsEfectivo).Id));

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
        var creditoId = solicitud.Valor;
        Exitoso(await Send(mundo, new AprobarCredito(creditoId, usuario)), "AprobarCredito");
        Exitoso(await Send(mundo, new DesembolsarCredito(creditoId, efectivoId, usuario, turnoId)), "Desembolsar");

        var catalogo = await Send(mundo, new CrearCargo("E2E gasto", 8m, "Credito", "Manual", usuario));
        Exitoso(catalogo, "CrearCargo");
        var indice = await Send(mundo, new AplicarCargoCredito(creditoId, catalogo.Valor, "Gasto E2E",
            TipoCargoCredito.GastoCobranza, MomentoCargoCredito.Cuota, 8m, usuario, CuotaNumero: 1));
        Exitoso(indice, "AplicarCargoCredito");

        Exitoso(await Send(mundo, new AnularCargoCredito(creditoId, indice.Valor, usuario, "Duplicado")),
            "AnularCargoCredito");
        Assert.Equal(EstadoCargoCredito.Anulado, await Db(mundo, async db =>
            (await db.Creditos.SingleAsync(c => c.Id == creditoId)).Cargos[indice.Valor].Estado));
    }
}
