using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Application.Contabilidad.Dtos;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Desktop.Bootstrap;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Seguridad;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Productos;
using SICAFIN.Domain.Personal;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Tests.E2E;

/// <summary>
/// Integración de journeys (parte 2): ahorro, caja y contabilidad punta a punta.
/// </summary>
public sealed class E2EJourneys2Tests : E2EJourneyTest
{
    [Fact]
    public async Task Ahorro_EscrituraConSaldoObsoleto_RechazaTodoYAdmiteReintento()
    {
        var mundo = await MundoLogueadoAsync("ahorro-concurrente");
        var socio = await SocioActivoAsync(mundo, "1101010104");
        var producto = await Send(mundo, new CrearProductoAhorro("Vista concurrencia", "Vista", 2.5m, mundo.Usuario, NombreCorto: "CONC"));
        Exitoso(producto, "crear producto");
        var turno = await TurnoAbiertoAsync(mundo, 500m);
        var efectivo = await Db(mundo, db => db.MediosPago.Where(m => m.EsEfectivo).Select(m => m.Id).FirstAsync());
        var apertura = await Send(mundo, new AbrirCuentaAhorro(socio, producto.Valor, mundo.Usuario,
            DepositoInicial: 100m, MedioPagoId: efectivo, TurnoId: turno));
        Exitoso(apertura, "abrir ahorro");

        using var alcanceAntiguo = mundo.Boot.Services.CreateScope();
        var dbAntigua = alcanceAntiguo.ServiceProvider.GetRequiredService<SicafinDbContext>();
        Assert.Equal(100m, (await dbAntigua.CuentasAhorro.SingleAsync(a => a.Id == apertura.Valor)).Saldo);

        Exitoso(await Send(mundo, new DepositarAhorro(apertura.Valor, 30m, efectivo, mundo.Usuario, turno)), "depositar desde otro contexto");
        var depositoPendiente = new DepositarAhorro(apertura.Valor, 20m, efectivo, mundo.Usuario, turno);
        var rechazado = await Rejected(mundo.Boot, () =>
            alcanceAntiguo.ServiceProvider.GetRequiredService<IMediator>().Send(depositoPendiente), "cambió");
        Assert.Equal("CONFLICT", Assert.Single(rechazado.Errores).Codigo);

        Exitoso(await Send(mundo, depositoPendiente), "reintentar con el saldo actualizado");
        var cuenta = await Db(mundo, db => db.CuentasAhorro.AsNoTracking().SingleAsync(c => c.Id == apertura.Valor));
        Assert.Equal(150m, cuenta.Saldo);
        Assert.Equal(3, cuenta.Movimientos.Count);
    }

    [Fact]
    public async Task Journey_Ahorro_AperturaDepositoRetiro_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("ahorro");
        var usuario = mundo.Usuario;

        var producto = await Send(mundo, new CrearProductoAhorro("E2E Vista", "Vista", 2.5m, usuario, NombreCorto: "T001"));
        Exitoso(producto, "CrearProductoAhorro");

        Guid sucursalId = await Db(mundo, db => Task.FromResult(db.Sucursales.First().Id));
        var socio = await Send(mundo, new RegistrarCliente("1101010104", "Cedula", "E2E", "Ahorro", sucursalId, usuario));
        Exitoso(socio, "RegistrarCliente");
        Exitoso(await Send(mundo, new AprobarCliente(socio.Valor, usuario)), "AprobarCliente");

        Guid efectivoId = await Db(mundo, db => Task.FromResult(db.MediosPago.First(m => m.EsEfectivo).Id));
        (Guid cajaAh, Guid personalAh) = await Db(mundo, async db =>
        {
            var suc = db.Sucursales.First().Id;
            var caja = Caja.Crear("E2E ahorro", suc);
            var personal = Personal.Crear("E2E", "Cajero", "1710034065", "0999999999", suc, false);
            db.Cajas.Add(caja);
            db.Personal.Add(personal);
            await db.SaveChangesAsync();
            return (caja.Id, personal.Id);
        });
        var turnoAh = await Send(mundo, new AbrirTurno(cajaAh, personalAh, 5000m, usuario));
        Exitoso(turnoAh, "AbrirTurnoAhorro");

        var cuenta = await Send(mundo, new AbrirCuentaAhorro(socio.Valor, producto.Valor, usuario,
            DepositoInicial: 200m, MedioPagoId: efectivoId, TurnoId: turnoAh.Valor));
        Exitoso(cuenta, "AbrirCuentaAhorro");

        Exitoso(await Send(mundo, new DepositarAhorro(cuenta.Valor, 150m, efectivoId, usuario, TurnoId: turnoAh.Valor)), "DepositarAhorro");
        Exitoso(await Send(mundo, new RetirarAhorro(cuenta.Valor, 100m, efectivoId, usuario, TurnoId: turnoAh.Valor)), "RetirarAhorro");

        var saldo = await Db(mundo, async db =>
            (await db.CuentasAhorro.SingleAsync(c => c.Id == cuenta.Valor)).Saldo);
        Assert.Equal(250m, saldo);
    }

    [Fact]
    public async Task Journey_Caja_TurnoConArqueoExacto_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("caja");
        var usuario = mundo.Usuario;

        (Guid cajaId, Guid personalId) = await Db(mundo, async db =>
        {
            var sucursalId = db.Sucursales.First().Id;
            var caja = Caja.Crear("E2E", sucursalId);
            var personal = Personal.Crear("E2E", "Cajero", "1710034065", "0999999999", sucursalId, false);
            db.Cajas.Add(caja);
            db.Personal.Add(personal);
            await db.SaveChangesAsync();
            return (caja.Id, personal.Id);
        });

        var turno = await Send(mundo, new AbrirTurno(cajaId, personalId, 1000m, usuario));
        Exitoso(turno, "AbrirTurno");

        Exitoso(await Send(mundo, new RegistrarMovimientoTurno(turno.Valor, "Entrada", 200m, usuario, "Deposito")), "Entrada");
        Exitoso(await Send(mundo, new RegistrarMovimientoTurno(turno.Valor, "Salida", 150m, usuario, "Retiro")), "Salida");

        var cierre = await Send(mundo, new CerrarTurno(turno.Valor, 1050m, usuario));
        Exitoso(cierre, "CerrarTurno");

        var (saldo, diferencia, abierto) = await Db(mundo, async db =>
        {
            var t = await db.TurnosCaja.SingleAsync(t => t.Id == turno.Valor);
            return (t.SaldoSistema, t.Diferencia, t.EstaAbierto);
        });
        Assert.Equal(1050m, saldo);
        Assert.Equal(0m, diferencia);
        Assert.False(abierto);
    }

    [Fact]
    public async Task Journey_AsientoManual_PublicadoYBalanceado_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("asiento");
        var usuario = mundo.Usuario;

        var numero = await Send(mundo, new RegistrarAsientoManual(
            "Ingresos", new DateOnly(2026, 10, 3), "E2E manual", null, usuario,
            [new PartidaDto("1.1.01.05.05", 100m, 0m), new PartidaDto("2.1.01.35.05", 0m, 100m)]));
        Exitoso(numero, "RegistrarAsientoManual");

        var (estado, debe, haber) = await Db(mundo, async db =>
        {
            var a = await db.AsientosContables.Include(x => x.Partidas).FirstAsync(x => x.Numero == numero.Valor);
            return (a.Estado, a.TotalDebe, a.TotalHaber);
        });
        Assert.Equal(SICAFIN.Domain.Contabilidad.EstadoAsiento.Publicado, estado);
        Assert.Equal(100m, debe);
        Assert.Equal(100m, haber);
    }
}
