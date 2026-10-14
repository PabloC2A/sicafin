using Microsoft.EntityFrameworkCore;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Tests.Desktop;

/// <summary>
/// Integración de journeys (parte 35): transferencias entre cuentas de ahorro sobre la base real cifrada. El dinero pasa de
/// una libreta a otra sin caja, cada lado asienta contra el pasivo de transferencias (que el contador debe haber
/// configurado) y lo rechazado no deja rastro.
/// </summary>
public sealed class E2EJourneys35Tests : E2EJourneyTest
{
    private const string Pasivo = "2.5.90.90.30";

    private static Task<CuentaAhorro> LeerAsync(Mundo mundo, Guid cuentaId) =>
        Db(mundo, db => db.CuentasAhorro.AsNoTracking().SingleAsync(c => c.Id == cuentaId));

    [Fact]
    public async Task Journey_Transferencia_MueveElDineroSinCajaYAsientaContraElPasivo_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("transferencias");
        var u = mundo.Usuario;

        var productoA = await Send(mundo, new CrearProductoAhorro("E2E Origen", "Vista", 2m, u, NombreCorto: "T037"));
        Exitoso(productoA, "CrearProductoAhorro origen");
        var productoB = await Send(mundo, new CrearProductoAhorro("E2E Destino", "Vista", 2m, u, NombreCorto: "T038"));
        Exitoso(productoB, "CrearProductoAhorro destino");
        var socioA = await SocioActivoAsync(mundo, "1101010104");
        var socioB = await SocioActivoAsync(mundo, "1701234567");
        var turno = await TurnoAbiertoAsync(mundo, 20000m);
        var efectivo = await Db(mundo, db => Task.FromResult(db.MediosPago.First(m => m.EsEfectivo).Id));
        var origen = await Send(mundo, new AbrirCuentaAhorro(socioA, productoA.Valor, u, 1000m, efectivo, turno));
        Exitoso(origen, "AbrirCuentaAhorro origen");
        var destino = await Send(mundo, new AbrirCuentaAhorro(socioB, productoB.Valor, u, 50m, efectivo, turno));
        Exitoso(destino, "AbrirCuentaAhorro destino");

        // Sin el pasivo de transferencias configurado no se transfiere: el contador decide esa cuenta.
        await Rejected(mundo.Boot,
            () => Send(mundo, new TransferirEntreCuentasAhorro(origen.Valor, destino.Valor, 100m, u)),
            "PasivoTransferencia");
        Exitoso(await Send(mundo, new CrearMapeoActividadFinanciera(ActividadFinanciera.PasivoTransferencia, Pasivo, u)),
            "CrearMapeoActividadFinanciera");

        // ---- La transferencia ---------------------------------------------------------------------
        var cajaAntes = await Db(mundo, async db => (await db.TurnosCaja.AsNoTracking().SingleAsync(t => t.Id == turno)).SaldoSistema);
        var transferencia = await Send(mundo, new TransferirEntreCuentasAhorro(origen.Valor, destino.Valor, 300m, u, "Pago de la renta"));
        Exitoso(transferencia, "TransferirEntreCuentasAhorro");

        var o = await LeerAsync(mundo, origen.Valor);
        var d = await LeerAsync(mundo, destino.Valor);
        Assert.Equal(700m, o.Saldo);
        Assert.Equal(350m, d.Saldo);
        var salida = o.Movimientos.Single(m => m.Tipo == TipoMovimientoAhorro.TransferenciaSalida);
        var entrada = d.Movimientos.Single(m => m.Tipo == TipoMovimientoAhorro.TransferenciaEntrada);
        Assert.Equal(transferencia.Valor, salida.OperacionId);
        Assert.Equal(transferencia.Valor, entrada.OperacionId);
        Assert.Contains("Pago de la renta", salida.Descripcion);

        // Sin caja: el efectivo del turno no se mueve.
        var cajaDespues = await Db(mundo, async db => (await db.TurnosCaja.AsNoTracking().SingleAsync(t => t.Id == turno)).SaldoSistema);
        Assert.Equal(cajaAntes, cajaDespues);

        // Dos asientos balanceados de la misma operación: control contra pasivo, y pasivo contra control.
        var asientos = await Db(mundo, db => db.AsientosContables.AsNoTracking()
            .Where(a => a.Origen.StartsWith("AHORRO_TRANSFERENCIA")).ToListAsync());
        Assert.Equal(2, asientos.Count);
        Assert.All(asientos, a => Assert.Equal(a.TotalDebe, a.TotalHaber));
        var asientoSalida = asientos.Single(a => a.Origen == "AHORRO_TRANSFERENCIA_SALIDA");
        Assert.Contains(asientoSalida.Partidas, p => p.CuentaCodigo == Pasivo && p.Haber == 300m);
        var asientoEntrada = asientos.Single(a => a.Origen == "AHORRO_TRANSFERENCIA_ENTRADA");
        Assert.Contains(asientoEntrada.Partidas, p => p.CuentaCodigo == Pasivo && p.Debe == 300m);
        Assert.Equal(asientoSalida.GrupoTransaccionId, asientoEntrada.GrupoTransaccionId);

        // Invariantes: el pasivo de transferencias queda en cero y el control contable es igual a las dos libretas.
        var partidas = await Db(mundo, async db => (await db.AsientosContables.AsNoTracking().ToListAsync())
            .SelectMany(a => a.Partidas).ToList());
        Assert.Equal(0m, partidas.Where(p => p.CuentaCodigo == Pasivo).Sum(p => p.Haber - p.Debe));
        Assert.Equal(o.Saldo + d.Saldo,
            partidas.Where(p => p.CuentaCodigo == "2.1.01.35.05").Sum(p => p.Haber - p.Debe));

        // ---- Lo rechazado no deja rastro ---------------------------------------------------------
        await Rejected(mundo.Boot,
            () => Send(mundo, new TransferirEntreCuentasAhorro(origen.Valor, destino.Valor, 701m, u)),
            "Saldo insuficiente para la transferencia");

        Exitoso(await Send(mundo, new BloquearCuentaAhorro(destino.Valor, "Creditos", "Orden judicial", u)), "Bloquear");
        await Rejected(mundo.Boot,
            () => Send(mundo, new TransferirEntreCuentasAhorro(origen.Valor, destino.Valor, 10m, u)),
            "créditos bloqueados");
        Exitoso(await Send(mundo, new DesbloquearCuentaAhorro(destino.Valor, "Creditos", u)), "Desbloquear");

        // Una transferencia no se deshace por un solo lado.
        await Rejected(mundo.Boot,
            () => Send(mundo, new DeshacerMovimientoAhorro(origen.Valor, salida.Id, "E2E error", u)),
            "no se deshace por un solo lado");

        // La libreta de cada cuenta sigue cuadrando: la suma firmada de sus renglones es su saldo.
        var final = await LeerAsync(mundo, origen.Valor);
        Assert.Equal(700m, final.Saldo);
        Assert.Equal(1000m - 300m, final.Movimientos.Where(m => m.Tipo == TipoMovimientoAhorro.Deposito).Sum(m => m.Monto)
            - final.Movimientos.Where(m => m.Tipo == TipoMovimientoAhorro.TransferenciaSalida).Sum(m => m.Monto));
    }
}
