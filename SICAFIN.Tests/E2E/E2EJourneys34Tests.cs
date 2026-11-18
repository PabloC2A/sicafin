using Microsoft.EntityFrameworkCore;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Ahorros.Consultas;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Domain.Ahorros;

namespace SICAFIN.Tests.E2E;

/// <summary>
/// Integración de journeys (parte 34): bloqueos y retención de fondos sobre la base real cifrada. Una retención baja lo
/// disponible sin mover el saldo ni asentar; un bloqueo frena la ventanilla pero no al sistema (el cierre nocturno sigue
/// devengando); lo que se rechaza no deja rastro.
/// </summary>
public sealed class E2EJourneys34Tests : E2EJourneyTest
{
    private static readonly DateOnly Dia = new(2026, 10, 5);

    private static Task<CuentaAhorro> LeerAsync(Mundo mundo, Guid cuentaId) =>
        Db(mundo, db => db.CuentasAhorro.AsNoTracking().SingleAsync(c => c.Id == cuentaId));

    [Fact]
    public async Task Journey_RetencionYBloqueo_FrenanLaVentanillaSinDetenerAlSistema_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("bloqueos");
        FijarFecha(mundo, Dia);
        var u = mundo.Usuario;

        var producto = await Send(mundo, new CrearProductoAhorro("E2E Bloqueos", "Vista", 12m, u, NombreCorto: "T036"));
        Exitoso(producto, "CrearProductoAhorro");
        var socio = await SocioActivoAsync(mundo, "1101010104");
        var turno = await TurnoAbiertoAsync(mundo, 20000m);
        var efectivo = await Db(mundo, db => Task.FromResult(db.MediosPago.First(m => m.EsEfectivo).Id));
        var cuenta = await Send(mundo, new AbrirCuentaAhorro(socio, producto.Valor, u, 1000m, efectivo, turno));
        Exitoso(cuenta, "AbrirCuentaAhorro");

        // ---- Retención: baja lo disponible sin mover el saldo ni asentar --------------------------
        var asientosAntes = await Db(mundo, db => db.AsientosContables.CountAsync());
        var retencion = await Send(mundo, new RetenerFondosCuentaAhorro(cuenta.Valor, 300m, "Garantía de crédito", u));
        Exitoso(retencion, "RetenerFondosCuentaAhorro");

        var conRetencion = await LeerAsync(mundo, cuenta.Valor);
        Assert.Equal(1000m, conRetencion.Saldo);
        Assert.Equal(300m, conRetencion.FondosRetenidos);
        Assert.Equal(700m, conRetencion.SaldoDisponible);
        Assert.Equal(asientosAntes, await Db(mundo, db => db.AsientosContables.CountAsync()));

        // Lo retenido no se puede retirar; lo disponible sí.
        await Rejected(mundo.Boot, () => Send(mundo, new RetirarAhorro(cuenta.Valor, 701m, efectivo, u, turno)),
            $"fondos retenidos {300m.ToString("N2", System.Globalization.CultureInfo.CurrentCulture)}");
        Exitoso(await Send(mundo, new RetirarAhorro(cuenta.Valor, 100m, efectivo, u, turno)), "RetirarAhorro 100");
        await Rejected(mundo.Boot,
            () => Send(mundo, new RetenerFondosCuentaAhorro(cuenta.Valor, 601m, "Otra", u)), "supera lo disponible");

        // ---- Bloqueo de débitos: frena retiros, no depósitos ni al sistema -------------------------
        Exitoso(await Send(mundo, new BloquearCuentaAhorro(cuenta.Valor, "Debitos", "Embargo judicial", u)), "Bloquear");
        await Rejected(mundo.Boot, () => Send(mundo, new RetirarAhorro(cuenta.Valor, 10m, efectivo, u, turno)),
            "débitos bloqueados (Embargo judicial)");
        Exitoso(await Send(mundo, new DepositarAhorro(cuenta.Valor, 50m, efectivo, u, turno)), "DepositarAhorro");
        await Rejected(mundo.Boot, () => Send(mundo, new BloquearCuentaAhorro(cuenta.Valor, "Debitos", "Otra vez", u)),
            "ya tiene los débitos bloqueados");

        // El cierre nocturno devenga igual: el bloqueo es de la ventanilla.
        await AsegurarPeriodoAsync(mundo, Dia.AddDays(2));
        FijarFecha(mundo, Dia.AddDays(2));
        Exitoso(await Send(mundo, new ProcesarCierreDiarioSistema(u)), "cierre con la cuenta bloqueada");
        var devengada = await LeerAsync(mundo, cuenta.Valor);
        Assert.Equal(Dia.AddDays(1), devengada.FechaUltimoDevengo);
        Assert.True(devengada.InteresCausado > 0m);

        // ---- Desbloqueo y liberación --------------------------------------------------------------
        await Rejected(mundo.Boot, () => Send(mundo, new DesbloquearCuentaAhorro(cuenta.Valor, "Creditos", u)),
            "no tiene los créditos bloqueados");
        Exitoso(await Send(mundo, new DesbloquearCuentaAhorro(cuenta.Valor, "Debitos", u)), "Desbloquear");
        Exitoso(await Send(mundo, new LiberarFondosCuentaAhorro(cuenta.Valor, retencion.Valor, u)), "Liberar");
        await Rejected(mundo.Boot,
            () => Send(mundo, new LiberarFondosCuentaAhorro(cuenta.Valor, retencion.Valor, u)), "ya fue liberada");

        var final = await LeerAsync(mundo, cuenta.Valor);
        Assert.False(final.TieneBloqueo);
        Assert.Equal(0m, final.FondosRetenidos);
        Assert.Equal(final.Saldo, final.SaldoDisponible);

        // La libreta y los movimientos de la caja siguen cuadrando: 1000 - 100 + 50 + el interés abonado, sin tocar lo rechazado.
        var depositos = final.Movimientos.Where(m => m.Tipo == TipoMovimientoAhorro.Deposito).Sum(m => m.Monto);
        var retiros = final.Movimientos.Where(m => m.Tipo == TipoMovimientoAhorro.Retiro).Sum(m => m.Monto);
        var intereses = final.Movimientos.Where(m => m.Tipo == TipoMovimientoAhorro.Interes).Sum(m => m.Monto);
        Assert.Equal(depositos - retiros + intereses, final.Saldo);
        Assert.Equal(1050m, depositos);
        Assert.Equal(100m, retiros);

        // El detalle que ve la pantalla trae los bloqueos y las retenciones.
        var detalle = await Send(mundo, new ObtenerCuentaAhorro(final.NumeroCuenta));
        Exitoso(detalle, "ObtenerCuentaAhorro");
        var liberada = Assert.Single(detalle.Valor.Retenciones!);
        Assert.False(liberada.Vigente);
        Assert.Equal("Garantía de crédito", liberada.Motivo);
    }

    private static async Task AsegurarPeriodoAsync(Mundo mundo, DateOnly dia) =>
        await Db(mundo, async db =>
        {
            if (!await db.PeriodosContables.AnyAsync(p => p.Anio == dia.Year && p.Mes == dia.Month))
            {
                db.PeriodosContables.Add(SICAFIN.Domain.Contabilidad.PeriodoContable.Crear(dia.Year, dia.Month));
                await db.SaveChangesAsync();
            }

            return 0;
        });
}
