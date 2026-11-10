using Microsoft.EntityFrameworkCore;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Aportes.Comandos;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Application.Productos.Dtos;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Tests.Desktop;

/// <summary>
/// Integración de journeys (parte 36): inactividad, abandono, cierre entregando el saldo y dividendo a la libreta, sobre la
/// base real cifrada y con el cierre nocturno como lo corre la app. Invariante: el control contable de ahorros es igual a las
/// libretas abiertas y el pasivo por cuentas inactivas es igual a lo abandonado.
/// </summary>
public sealed class E2EJourneys36Tests : E2EJourneyTest
{
    private static readonly DateOnly Dia0 = new(2026, 10, 1);
    private const string Control = "2.1.01.35.05";
    private const string PasivoInactivas = "2.5.90.90.30";

    private static Task<CuentaAhorro> LeerAsync(Mundo mundo, Guid cuentaId) =>
        Db(mundo, db => db.CuentasAhorro.AsNoTracking().SingleAsync(c => c.Id == cuentaId));

    private static async Task CerrarLaNocheAsync(Mundo mundo, int diasDespues)
    {
        FijarFecha(mundo, Dia0.AddDays(diasDespues));
        Exitoso(await Send(mundo, new ProcesarCierreDiarioSistema(mundo.Usuario)), $"cierre del día +{diasDespues}");
    }

    [Fact]
    public async Task Journey_Inactividad_PasaPorInactivaDormidaYAbandonada_YElSaldoQuedaEnElPasivo_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("inactividad");
        FijarFecha(mundo, Dia0);
        var u = mundo.Usuario;

        var producto = await Send(mundo, new CrearProductoAhorro("E2E Inactividad", "Vista", 6m, u, NombreCorto: "T040",
            Inactividad: new InactividadAhorroDto(true, 30, 60, 90)));
        Exitoso(producto, "CrearProductoAhorro con seguimiento");
        var socioA = await SocioActivoAsync(mundo, "1101010104");
        var socioB = await SocioActivoAsync(mundo, "1701234567");
        var turno = await TurnoAbiertoAsync(mundo, 50000m);
        var efectivo = await Db(mundo, db => Task.FromResult(db.MediosPago.First(m => m.EsEfectivo).Id));
        var a1 = await Send(mundo, new AbrirCuentaAhorro(socioA, producto.Valor, u, 1000m, efectivo, turno));
        Exitoso(a1, "AbrirCuentaAhorro A1");
        var b1 = await Send(mundo, new AbrirCuentaAhorro(socioB, producto.Valor, u, 200m, efectivo, turno));
        Exitoso(b1, "AbrirCuentaAhorro B1");

        // ---- A los 35 días: las dos pasan a inactivas ---------------------------------------------
        await CerrarLaNocheAsync(mundo, 35);
        Assert.Equal(ActividadDeCuenta.Inactiva, (await LeerAsync(mundo, a1.Valor)).Actividad);
        Assert.Equal(ActividadDeCuenta.Inactiva, (await LeerAsync(mundo, b1.Valor)).Actividad);

        // ---- Un depósito de A1 la devuelve a normal ----------------------------------------------
        FijarFecha(mundo, Dia0.AddDays(40));
        Exitoso(await Send(mundo, new DepositarAhorro(a1.Valor, 50m, efectivo, u, turno)), "DepositarAhorro A1");
        Assert.Equal(ActividadDeCuenta.Normal, (await LeerAsync(mundo, a1.Valor)).Actividad);

        // ---- A los 65 días B1 ya es dormida; A1 (25 días desde su depósito) sigue normal ------------
        await CerrarLaNocheAsync(mundo, 65);
        Assert.Equal(ActividadDeCuenta.Dormida, (await LeerAsync(mundo, b1.Valor)).Actividad);
        Assert.Equal(ActividadDeCuenta.Normal, (await LeerAsync(mundo, a1.Valor)).Actividad);

        // ---- A los 100 días B1 se abandona: abona su interés, entrega el saldo al pasivo y se cierra -
        await CerrarLaNocheAsync(mundo, 100);
        var abandonada = await LeerAsync(mundo, b1.Valor);
        Assert.Equal(EstadoCuentaAhorro.Cerrada, abandonada.Estado);
        Assert.Equal(ActividadDeCuenta.Abandonada, abandonada.Actividad);
        Assert.Equal(0m, abandonada.Saldo);
        var interes = abandonada.Movimientos.Where(m => m.Tipo == TipoMovimientoAhorro.Interes).Sum(m => m.Monto);
        var entregado = abandonada.Movimientos.Single(m => m.Tipo == TipoMovimientoAhorro.Abandono).Monto;
        Assert.True(interes > 0m);
        Assert.Equal(200m + interes - abandonada.Movimientos.Where(m => m.Tipo == TipoMovimientoAhorro.Retencion).Sum(m => m.Monto),
            entregado);

        // A1 (60 días sin movimiento): inactiva y dormida en la misma corrida, no se abandona todavía.
        Assert.Equal(ActividadDeCuenta.Dormida, (await LeerAsync(mundo, a1.Valor)).Actividad);

        // Volver a correr el mismo día no cambia nada.
        var repetido = await Send(mundo, new ProcesarCierreDiarioSistema(u));
        Exitoso(repetido, "cierre repetido");
        Assert.Equal(0, repetido.Valor.CuentasInactivadas + repetido.Valor.CuentasDormidas + repetido.Valor.CuentasAbandonadas);

        // ---- Invariantes contables ---------------------------------------------------------------
        var partidas = await Db(mundo, async db => (await db.AsientosContables.AsNoTracking().ToListAsync())
            .SelectMany(a => a.Partidas).ToList());
        var a1Leida = await LeerAsync(mundo, a1.Valor);
        Assert.Equal(a1Leida.Saldo, partidas.Where(p => p.CuentaCodigo == Control).Sum(p => p.Haber - p.Debe));
        Assert.Equal(entregado, partidas.Where(p => p.CuentaCodigo == PasivoInactivas).Sum(p => p.Haber - p.Debe));

        // ---- Dividendo a la libreta: A1 vuelve a ser normal y el excedente sale de los aportes ----
        var aporteProducto = await Send(mundo, new CrearProductoAporte("E2E Aporte Inactividad", 10m, u));
        Exitoso(aporteProducto, "CrearProductoAporte");
        var aporte = await Send(mundo, new AbrirCuentaAporte(socioA, aporteProducto.Valor, u));
        Exitoso(aporte, "AbrirCuentaAporte");
        Exitoso(await Send(mundo, new ComprarCertificados(aporte.Valor, 10, efectivo, u, TurnoId: turno)),
            "ComprarCertificados");
        Exitoso(await Send(mundo, new DistribuirExcedentes(2025, 50m, u)), "DistribuirExcedentes");

        var otroSocio = await Send(mundo, new PagarDividendoACuentaAhorro(aporte.Valor, b1.Valor, u));
        Assert.False(otroSocio.EsExitoso); // la cuenta de B es de otro socio y además está cerrada
        var pagado = await Send(mundo, new PagarDividendoACuentaAhorro(aporte.Valor, a1.Valor, u));
        Exitoso(pagado, "PagarDividendoACuentaAhorro");
        Assert.Equal(50m, pagado.Valor);
        var conDividendo = await LeerAsync(mundo, a1.Valor);
        Assert.Equal(a1Leida.Saldo + 50m, conDividendo.Saldo);
        Assert.Equal(ActividadDeCuenta.Normal, conDividendo.Actividad);
        await Rejected(mundo.Boot, () => Send(mundo, new PagarDividendoACuentaAhorro(aporte.Valor, a1.Valor, u)),
            "no tiene excedentes por pagar");

        // ---- Cerrar entregando el saldo ---------------------------------------------------------------
        await Rejected(mundo.Boot, () => Send(mundo, new CerrarCuentaAhorro(a1.Valor, u)), "tiene saldo");
        var cajaAntes = await Db(mundo, async db => (await db.TurnosCaja.AsNoTracking().SingleAsync(t => t.Id == turno)).SaldoSistema);
        Exitoso(await Send(mundo, new CerrarCuentaAhorro(a1.Valor, u, RetirarSaldo: true, MedioPagoId: efectivo, TurnoId: turno)),
            "CerrarCuentaAhorro entregando el saldo");

        var cerrada = await LeerAsync(mundo, a1.Valor);
        Assert.Equal(EstadoCuentaAhorro.Cerrada, cerrada.Estado);
        Assert.Equal(0m, cerrada.Saldo);
        var entrega = cerrada.Movimientos.Last(m => m.Tipo == TipoMovimientoAhorro.Retiro).Monto;
        var cajaDespues = await Db(mundo, async db => (await db.TurnosCaja.AsNoTracking().SingleAsync(t => t.Id == turno)).SaldoSistema);
        Assert.Equal(cajaAntes - entrega, cajaDespues);

        // Con todas las libretas cerradas el control contable queda en cero.
        var final = await Db(mundo, async db => (await db.AsientosContables.AsNoTracking().ToListAsync())
            .SelectMany(a => a.Partidas).Where(p => p.CuentaCodigo == Control).Sum(p => p.Haber - p.Debe));
        Assert.Equal(0m, final);
    }
}
