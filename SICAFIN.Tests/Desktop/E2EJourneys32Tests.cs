using Microsoft.EntityFrameworkCore;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Domain.Ahorros;

namespace SICAFIN.Tests.Desktop;

/// <summary>
/// Integración de journeys (parte 32): corregir un depósito o un retiro de ventanilla sobre la base real cifrada. El
/// movimiento se deshace con un renglón de sentido contrario, un asiento inverso y el efectivo corregido en el mismo
/// turno; solo mientras el turno siga abierto y el interés no haya contado el movimiento.
/// </summary>
public sealed class E2EJourneys32Tests : E2EJourneyTest
{
    private sealed record Escenario(Mundo Mundo, string Usuario, Guid CuentaId, Guid TurnoId, Guid EfectivoId);

    private async Task<Escenario> PrepararAsync(string nombre, string cedula, string nombreCorto)
    {
        var mundo = await MundoLogueadoAsync(nombre);
        var u = mundo.Usuario;

        var producto = await Send(mundo, new CrearProductoAhorro("E2E Vista Corrige", "Vista", 12m, u, NombreCorto: nombreCorto));
        Exitoso(producto, "CrearProductoAhorro");
        var socioId = await SocioActivoAsync(mundo, cedula);
        var turnoId = await TurnoAbiertoAsync(mundo, 20000m);
        Guid efectivoId = await Db(mundo, db => Task.FromResult(db.MediosPago.First(m => m.EsEfectivo).Id));
        var cuenta = await Send(mundo, new AbrirCuentaAhorro(socioId, producto.Valor, u,
            DepositoInicial: 1000m, MedioPagoId: efectivoId, TurnoId: turnoId));
        Exitoso(cuenta, "AbrirCuentaAhorro");
        return new Escenario(mundo, u, cuenta.Valor, turnoId, efectivoId);
    }

    private static async Task<(decimal Saldo, int Reversos)> EstadoAsync(Escenario e) =>
        await Db(e.Mundo, async db =>
        {
            var c = await db.CuentasAhorro.AsNoTracking().SingleAsync(x => x.Id == e.CuentaId);
            return (c.Saldo, c.Movimientos.Count(m => m.ReversaMovimientoId != null));
        });

    private static Task<decimal> CajaAsync(Escenario e) =>
        Db(e.Mundo, async db => (await db.TurnosCaja.AsNoTracking().SingleAsync(t => t.Id == e.TurnoId)).SaldoSistema);

    private static Task<Guid> UltimoMovimientoAsync(Escenario e) =>
        Db(e.Mundo, async db => (await db.CuentasAhorro.AsNoTracking().SingleAsync(x => x.Id == e.CuentaId))
            .Movimientos.OrderBy(m => m.Fecha).ThenBy(m => m.SaldoPosterior).Last().Id);

    [Fact]
    public async Task Journey_DeshacerUnDeposito_RevierteLibretaCajaYAsiento_PuntaAPunta()
    {
        var e = await PrepararAsync("deshacer", "1101010104", "T032");
        var u = e.Usuario;
        var cajaAntes = await CajaAsync(e);

        Exitoso(await Send(e.Mundo, new DepositarAhorro(e.CuentaId, 200m, e.EfectivoId, u, e.TurnoId)), "Depositar");
        var deposito = await Db(e.Mundo, async db => (await db.CuentasAhorro.AsNoTracking().SingleAsync(x => x.Id == e.CuentaId))
            .Movimientos.Single(m => m.Tipo == TipoMovimientoAhorro.Deposito && m.Monto == 200m));
        Assert.Equal(cajaAntes + 200m, await CajaAsync(e));

        var reverso = await Send(e.Mundo, new DeshacerMovimientoAhorro(e.CuentaId, deposito.Id, "E2E digitó 200 por 20", u));
        Exitoso(reverso, "DeshacerMovimientoAhorro");

        // La libreta, la caja y el asiento cuentan lo mismo.
        var (saldo, reversos) = await EstadoAsync(e);
        Assert.Equal(1000m, saldo);
        Assert.Equal(1, reversos);
        Assert.Equal(cajaAntes, await CajaAsync(e));

        var movimiento = await Db(e.Mundo, async db => (await db.CuentasAhorro.AsNoTracking().SingleAsync(x => x.Id == e.CuentaId))
            .Movimientos.Single(m => m.Id == reverso.Valor));
        Assert.Equal(TipoMovimientoAhorro.ReversoDeposito, movimiento.Tipo);
        Assert.Equal(deposito.Id, movimiento.ReversaMovimientoId);

        // El efectivo del reverso queda unido a su operación.
        var cajaDelReverso = await Db(e.Mundo, async db => (await db.TurnosCaja.AsNoTracking().SingleAsync(t => t.Id == e.TurnoId))
            .Movimientos.Single(m => m.OperacionId == movimiento.OperacionId));
        Assert.Equal(200m, cajaDelReverso.Monto);
        Assert.Equal(SICAFIN.Domain.Caja.TipoMovimientoCaja.Salida, cajaDelReverso.Tipo);

        var asiento = await Db(e.Mundo, db => db.AsientosContables.AsNoTracking()
            .SingleAsync(a => a.Origen == "AHORRO_REVERSO_DEPOSITO"));
        Assert.Contains(asiento.Partidas, p => p.CuentaCodigo == "2.1.01.35.05" && p.Debe == 200m);
        Assert.Contains(asiento.Partidas, p => p.CuentaCodigo == "1.1.01.05.05" && p.Haber == 200m);
        Assert.Equal(asiento.TotalDebe, asiento.TotalHaber);

        // Invariante: el control contable de ahorros es igual a la libreta.
        var control = await Db(e.Mundo, async db => (await db.AsientosContables.AsNoTracking().ToListAsync())
            .SelectMany(a => a.Partidas).Where(p => p.CuentaCodigo == "2.1.01.35.05").Sum(p => p.Haber - p.Debe));
        Assert.Equal(saldo, control);

        // No se deshace dos veces ni se deshace el reverso.
        await Rejected(e.Mundo.Boot, () => Send(e.Mundo, new DeshacerMovimientoAhorro(e.CuentaId, deposito.Id, "E2E otra vez", u)),
            "ya fue deshecho");
        await Rejected(e.Mundo.Boot, () => Send(e.Mundo, new DeshacerMovimientoAhorro(e.CuentaId, reverso.Valor, "E2E reverso", u)),
            "Solo se deshacen depósitos y retiros");
    }

    [Fact]
    public async Task Journey_AjustarUnRetiro_RegistraElMontoCorrectoEnUnaSolaOperacion_PuntaAPunta()
    {
        var e = await PrepararAsync("ajustar", "1101010104", "T033");
        var u = e.Usuario;

        Exitoso(await Send(e.Mundo, new RetirarAhorro(e.CuentaId, 300m, e.EfectivoId, u, e.TurnoId)), "Retirar");
        var retiro = await UltimoMovimientoAsync(e);
        var cajaConRetiro = await CajaAsync(e);
        Assert.Equal(700m, (await EstadoAsync(e)).Saldo);

        var nuevo = await Send(e.Mundo, new AjustarMovimientoAhorro(e.CuentaId, retiro, 250m, "E2E eran 250", u));
        Exitoso(nuevo, "AjustarMovimientoAhorro");

        Assert.Equal(750m, (await EstadoAsync(e)).Saldo);
        Assert.Equal(cajaConRetiro + 50m, await CajaAsync(e)); // devolvió 300 y entregó 250

        // Un ajuste que no cabe no deja nada a medias: el retiro original sigue vigente.
        var saldoAntes = (await EstadoAsync(e)).Saldo;
        var cajaAntes = await CajaAsync(e);
        await Rejected(e.Mundo.Boot, () => Send(e.Mundo,
            new AjustarMovimientoAhorro(e.CuentaId, nuevo.Valor, 5000m, "E2E no alcanza", u)), "Saldo insuficiente");
        Assert.Equal(saldoAntes, (await EstadoAsync(e)).Saldo);
        Assert.Equal(cajaAntes, await CajaAsync(e));

        await Rejected(e.Mundo.Boot, () => Send(e.Mundo,
            new AjustarMovimientoAhorro(e.CuentaId, nuevo.Valor, 250m, "E2E igual", u)), "es igual al registrado");
    }

    [Fact]
    public async Task Journey_ConElTurnoCerrado_SeCorrigeConUnaOperacionCompensatoria_PuntaAPunta()
    {
        var e = await PrepararAsync("turno-cerrado", "1101010104", "T034");
        var u = e.Usuario;

        Exitoso(await Send(e.Mundo, new DepositarAhorro(e.CuentaId, 80m, e.EfectivoId, u, e.TurnoId)), "Depositar");
        var deposito = await UltimoMovimientoAsync(e);
        Exitoso(await Send(e.Mundo, new CerrarTurno(e.TurnoId, await CajaAsync(e), u)), "CerrarTurno");

        await Rejected(e.Mundo.Boot, () => Send(e.Mundo,
            new DeshacerMovimientoAhorro(e.CuentaId, deposito, "E2E tarde", u)), "ya está cerrado");

        Assert.Equal(1080m, (await EstadoAsync(e)).Saldo);
        Assert.Equal(0, (await EstadoAsync(e)).Reversos);
    }

    [Fact]
    public async Task Journey_UnMovimientoQueElInteresYaContó_NoSeDeshace_PuntaAPunta()
    {
        var e = await PrepararAsync("devengado", "1101010104", "T035");
        var u = e.Usuario;

        Exitoso(await Send(e.Mundo, new DepositarAhorro(e.CuentaId, 60m, e.EfectivoId, u, e.TurnoId)), "Depositar");
        var deposito = await UltimoMovimientoAsync(e);

        // El día siguiente todavía no se ha devengado nada: el interés de una cuenta nueva arranca el día después de abrirla.
        FijarFecha(e.Mundo, new DateOnly(2026, 10, 4));
        Exitoso(await Send(e.Mundo, new EjecutarInteresMensual(u)), "EjecutarInteresMensual (primer día)");

        // Dos días después el proceso nocturno ya devengó el 4 de octubre, con el depósito del 3 en el saldo.
        FijarFecha(e.Mundo, new DateOnly(2026, 10, 5));
        Exitoso(await Send(e.Mundo, new EjecutarInteresMensual(u)), "EjecutarInteresMensual");

        await Rejected(e.Mundo.Boot, () => Send(e.Mundo,
            new DeshacerMovimientoAhorro(e.CuentaId, deposito, "E2E al día siguiente", u)),
            "ya cuenta en el interés devengado");
        Assert.Equal(1060m, (await EstadoAsync(e)).Saldo);
    }
}
