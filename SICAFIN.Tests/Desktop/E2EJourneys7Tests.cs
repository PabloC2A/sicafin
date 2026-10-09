using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Application.Productos.Comandos;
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
/// Integración de journeys (parte 7): garante ejecutado, interés mensual y cierre de período.
/// </summary>
[Collection("BootstrapLifecycle")]
public sealed class E2EJourneys7Tests : E2EJourneyTest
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
        var dir = Path.Combine(Path.GetTempPath(), $"sicafin-e2e7-{nombre}-" + Guid.NewGuid().ToString("N"));
        return Own(Bootstrapper.Iniciar(["--environment", "Development"],
            rutaDbOverride: Path.Combine(dir, "e2e.db"),
            claveDbOverride: $"E2E7-{nombre}-local",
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

    private static async Task<Guid> TurnoAbiertoAsync(Mundo mundo)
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
        var turno = await Send(mundo, new AbrirTurno(cajaId, personalId, 20000m, usuario));
        Exitoso(turno, "AbrirTurno");
        return turno.Valor;
    }

    [Fact]
    public async Task Journey_Garante_EjecucionAmortizaDeuda_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("ejecutar-garante");
        var usuario = mundo.Usuario;

        var deudorId = await SocioActivoAsync(mundo, "1101010104");
        var garanteId = await SocioActivoAsync(mundo, "1701234567");
        var turnoId = await TurnoAbiertoAsync(mundo);
        Guid efectivoId = await Db(mundo, db => Task.FromResult(db.MediosPago.First(m => m.EsEfectivo).Id));

        var producto = await Send(mundo, new CrearProductoCredito("E2E Garante", 12m, 100m, 10000m, 24,
            usuario, TasaMoraAnual: 6m, RequiereGarante: true));
        Exitoso(producto, "CrearProductoCredito");

        var solicitud = await Send(mundo, new SolicitarCredito(deudorId, producto.Valor, 1200m, 12, usuario,
            Garantes: [new GaranteSolicitado(garanteId, 1200m)]));
        Exitoso(solicitud, "SolicitarCredito");
        var creditoId = solicitud.Valor;
        Exitoso(await Send(mundo, new AprobarCredito(creditoId, usuario)), "AprobarCredito");
        Exitoso(await Send(mundo, new DesembolsarCredito(creditoId, efectivoId, usuario, turnoId)), "Desembolsar");

        Exitoso(await Send(mundo, new EjecutarGarante(creditoId, 0, 200m, efectivoId, usuario, turnoId)),
            "EjecutarGarante");

        var ficha = (await Send(mundo, new ObtenerCredito(creditoId))).Valor;
        Assert.True(ficha.SaldoCapital < 1200m);
    }

    [Fact]
    public async Task Journey_Ahorro_InteresMensualCapitaliza_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("interes");
        var usuario = mundo.Usuario;

        var producto = await Send(mundo, new CrearProductoAhorro("E2E Vista", "Vista", 12m, usuario));
        Exitoso(producto, "CrearProductoAhorro");

        var socioId = await SocioActivoAsync(mundo, "1101010104");
        var turnoId = await TurnoAbiertoAsync(mundo);
        Guid efectivoId = await Db(mundo, db => Task.FromResult(db.MediosPago.First(m => m.EsEfectivo).Id));

        var cuenta = await Send(mundo, new AbrirCuentaAhorro(socioId, producto.Valor, usuario,
            DepositoInicial: 1200m, MedioPagoId: efectivoId, TurnoId: turnoId));
        Exitoso(cuenta, "AbrirCuentaAhorro");

        // Simula un mes de antigüedad para que el corte mensual la procese.
        await Db(mundo, async db =>
        {
            var c = await db.CuentasAhorro.SingleAsync(x => x.Id == cuenta.Valor);
            db.Entry(c).Property(x => x.FechaApertura).CurrentValue = new DateOnly(2026, 9, 3);
            db.Entry(c).Property(x => x.FechaUltimoInteres).CurrentValue = new DateOnly(2026, 9, 3);
            await db.SaveChangesAsync();
            return 0;
        });

        var corridas = await Send(mundo, new EjecutarInteresMensual(30, usuario));
        Exitoso(corridas, "EjecutarInteresMensual");
        Assert.Equal(1, corridas.Valor);

        var saldo = await Db(mundo, async db =>
            (await db.CuentasAhorro.SingleAsync(c => c.Id == cuenta.Valor)).Saldo);
        Assert.Equal(1211.60m, saldo);
    }

    [Fact]
    public async Task Journey_Ahorro_InteresMensual_LibroCuadraConElSaldo()
    {
        // Invariante de dinero: el saldo de la cuenta es la suma firmada de sus movimientos persistidos.
        var mundo = await MundoLogueadoAsync("interes-libro");
        var usuario = mundo.Usuario;

        var producto = await Send(mundo, new CrearProductoAhorro("E2E Vista Libro", "Vista", 12m, usuario));
        Exitoso(producto, "CrearProductoAhorro");

        var socioId = await SocioActivoAsync(mundo, "1101010104");
        var turnoId = await TurnoAbiertoAsync(mundo);
        Guid efectivoId = await Db(mundo, db => Task.FromResult(db.MediosPago.First(m => m.EsEfectivo).Id));

        var cuenta = await Send(mundo, new AbrirCuentaAhorro(socioId, producto.Valor, usuario,
            DepositoInicial: 1200m, MedioPagoId: efectivoId, TurnoId: turnoId));
        Exitoso(cuenta, "AbrirCuentaAhorro");

        await Db(mundo, async db =>
        {
            var c = await db.CuentasAhorro.SingleAsync(x => x.Id == cuenta.Valor);
            db.Entry(c).Property(x => x.FechaApertura).CurrentValue = new DateOnly(2026, 9, 3);
            db.Entry(c).Property(x => x.FechaUltimoInteres).CurrentValue = new DateOnly(2026, 9, 3);
            await db.SaveChangesAsync();
            return 0;
        });

        Exitoso(await Send(mundo, new EjecutarInteresMensual(30, usuario)), "EjecutarInteresMensual");

        var (saldo, movimientos) = await Db(mundo, async db =>
        {
            var c = await db.CuentasAhorro.Include(x => x.Movimientos).SingleAsync(x => x.Id == cuenta.Valor);
            return (c.Saldo, c.Movimientos.Select(m => (m.Tipo, m.Monto)).ToList());
        });

        Assert.Contains(movimientos, m => m.Tipo == SICAFIN.Domain.Ahorros.TipoMovimientoAhorro.Interes);
        Assert.Contains(movimientos, m => m.Tipo == SICAFIN.Domain.Ahorros.TipoMovimientoAhorro.Retencion);
        var suma = movimientos.Sum(m => m.Tipo is SICAFIN.Domain.Ahorros.TipoMovimientoAhorro.Retiro
            or SICAFIN.Domain.Ahorros.TipoMovimientoAhorro.Cargo
            or SICAFIN.Domain.Ahorros.TipoMovimientoAhorro.Retencion
            ? -m.Monto : m.Monto);
        Assert.Equal(saldo, suma);
        Assert.Equal(1211.60m, saldo);
    }

    [Fact]
    public async Task Journey_Ahorro_InteresMensual_LoteRechazadoNoDejaCambiosAMedias()
    {
        // Si el lote no puede contabilizarse, ninguna cuenta queda con interés aplicado ni movimientos a medias.
        var mundo = await MundoLogueadoAsync("interes-rechazo");
        var usuario = mundo.Usuario;

        var producto = await Send(mundo, new CrearProductoAhorro("E2E Vista Rechazo", "Vista", 12m, usuario));
        Exitoso(producto, "CrearProductoAhorro");

        var socioId = await SocioActivoAsync(mundo, "1101010104");
        var turnoId = await TurnoAbiertoAsync(mundo);
        Guid efectivoId = await Db(mundo, db => Task.FromResult(db.MediosPago.First(m => m.EsEfectivo).Id));
        Guid sucursalId = await Db(mundo, db => Task.FromResult(db.Sucursales.First().Id));

        var cuenta = await Send(mundo, new AbrirCuentaAhorro(socioId, producto.Valor, usuario,
            DepositoInicial: 1200m, MedioPagoId: efectivoId, TurnoId: turnoId));
        Exitoso(cuenta, "AbrirCuentaAhorro");

        await Db(mundo, async db =>
        {
            var c = await db.CuentasAhorro.SingleAsync(x => x.Id == cuenta.Valor);
            db.Entry(c).Property(x => x.FechaApertura).CurrentValue = new DateOnly(2026, 9, 3);
            db.Entry(c).Property(x => x.FechaUltimoInteres).CurrentValue = new DateOnly(2026, 9, 3);
            await db.SaveChangesAsync();
            return 0;
        });

        // El corte del 3 de octubre queda bloqueado por el cierre contable: el lote no puede contabilizarse.
        Exitoso(await Send(mundo, new RegistrarCierreContable(sucursalId, new DateOnly(2026, 10, 3), usuario, "Cierre vigente")),
            "Cierre vigente");
        // Único cambio permitido: la bitácora del proceso registra el fallo. Todo lo demás queda igual.
        await Rejected(mundo.Boot, () => Send(mundo, new EjecutarInteresMensual(30, usuario)),
            "bloqueada por el cierre contable", "EjecucionesProceso", "ProcesosProgramados");

        var (saldo, tipos, fechaInteres) = await Db(mundo, async db =>
        {
            var c = await db.CuentasAhorro.Include(x => x.Movimientos).SingleAsync(x => x.Id == cuenta.Valor);
            return (c.Saldo, c.Movimientos.Select(m => m.Tipo).ToList(), c.FechaUltimoInteres);
        });
        Assert.Equal(1200m, saldo);
        Assert.Equal(new[] { SICAFIN.Domain.Ahorros.TipoMovimientoAhorro.Deposito }, tipos);
        Assert.Equal(new DateOnly(2026, 9, 3), fechaInteres);
    }

    [Fact]
    public async Task Journey_Contabilidad_CerrarPeriodo_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("periodo");
        var usuario = mundo.Usuario;

        var cierre = await Send(mundo, new CerrarPeriodo(2026, 10, usuario));
        Exitoso(cierre, "CerrarPeriodo");

        var abierto = await Db(mundo, async db =>
            (await db.PeriodosContables.SingleAsync(p => p.Anio == 2026 && p.Mes == 10)).Abierto);
        Assert.False(abierto);
        await Rejected(mundo.Boot, () => Send(mundo,
            new RegistrarAsientoManual("Ingresos", new DateOnly(2026, 10, 3), "E2E período cerrado", null, usuario,
                [new SICAFIN.Application.Contabilidad.Dtos.PartidaDto("1.1.01.05.05", 100m, 0m),
                 new SICAFIN.Application.Contabilidad.Dtos.PartidaDto("2.1.01.35.05", 0m, 100m)])), "no está abierto");
    }
}
