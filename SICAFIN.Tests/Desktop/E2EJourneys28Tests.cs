using Microsoft.EntityFrameworkCore;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Application.Contabilidad.Dtos;
using SICAFIN.Application.Productos.Comandos;

namespace SICAFIN.Tests.Desktop;

/// <summary>
/// Integración de journeys (parte 28): asientos manuales y reverso con las reglas del sistema
/// (<c>createJournalEntry</c> y <c>revertJournalEntry</c>) sobre la base real cifrada.
/// </summary>
public sealed class E2EJourneys28Tests : E2EJourneyTest
{
    private static readonly DateOnly Hoy = new(2026, 10, 3);

    private static IReadOnlyList<PartidaDto> Par(string debe, string haber, decimal monto) =>
        [new PartidaDto(debe, monto, 0m), new PartidaDto(haber, 0m, monto)];

    private static async Task<Guid> IdDelAsientoAsync(Mundo mundo, int numero) =>
        await Db(mundo, async db => (await db.AsientosContables.SingleAsync(a => a.Numero == numero)).Id);

    [Fact]
    public async Task Journey_AsientoManual_BanderaFechaCierreYReverso_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("manual");
        var u = mundo.Usuario;
        Guid agencia = await Db(mundo, db => Task.FromResult(db.Sucursales.First().Id));

        // Una cuenta que no admite asientos manuales y otra libre, bajo un grupo agrupador.
        Exitoso(await Send(mundo, new CrearCuentaContable("7", "E2E Clase manual", false, u)), "cuenta 7");
        Exitoso(await Send(mundo, new CrearCuentaContable("7.9", "E2E Grupo manual", false, u)), "cuenta 7.9");
        Exitoso(await Send(mundo,
            new CrearCuentaContable("7.9.01", "E2E Controlada", true, u, PermiteAsientoManual: false)), "cuenta 7.9.01");
        Exitoso(await Send(mundo, new CrearCuentaContable("7.9.02", "E2E Libre", true, u)), "cuenta 7.9.02");

        // La cuenta controlada la mueven las operaciones: un asiento a mano se rechaza y no deja rastro.
        await Rejected(mundo.Boot, () => Send(mundo,
            new RegistrarAsientoManual("Diario", Hoy, "E2E a cuenta controlada", null, u, Par("7.9.01", "7.9.02", 100m))),
            "no admite asientos manuales");

        Exitoso(await Send(mundo, new ActualizarCuentaContable("7.9.01", u, PermiteAsientoManual: true)),
            "habilitar asientos manuales");
        var manual = await Send(mundo,
            new RegistrarAsientoManual("Diario", Hoy, "E2E manual", null, u, Par("7.9.01", "7.9.02", 100m)));
        Exitoso(manual, "RegistrarAsientoManual");

        // Se rechaza la fecha futura.
        await Rejected(mundo.Boot, () => Send(mundo,
            new RegistrarAsientoManual("Diario", Hoy.AddDays(1), "E2E futuro", null, u, Par("7.9.01", "7.9.02", 5m))),
            "no puede ser futura");

        // El reverso se asienta en la fecha operativa, referencia al original, y el asiento no se reversa dos veces.
        var original = await IdDelAsientoAsync(mundo, manual.Valor);
        var reverso = await Send(mundo, new ReversarAsiento(original, "E2E error de digitación", u));
        Exitoso(reverso, "ReversarAsiento");
        var (fechaOriginal, fechaReverso, reversado, agenciaReverso) = await Db(mundo, async db =>
        {
            var a = await db.AsientosContables.SingleAsync(x => x.Numero == manual.Valor);
            var r = await db.AsientosContables.SingleAsync(x => x.Numero == reverso.Valor);
            return (a.Fecha, r.Fecha, a.EsReversado, r.SucursalId);
        });
        Assert.Equal(Hoy, fechaReverso);
        Assert.Equal(Hoy, fechaOriginal);
        Assert.True(reversado);
        Assert.Equal(agencia, agenciaReverso);
        await Rejected(mundo.Boot, () => Send(mundo, new ReversarAsiento(original, "E2E otra vez", u)),
            "ya ha sido reversado");

        // Un reverso hecho por error se deshace reversándolo: vuelve a regir el asiento original.
        var reversoDelReverso = await Send(mundo,
            new ReversarAsiento(await IdDelAsientoAsync(mundo, reverso.Valor), "E2E el reverso fue un error", u));
        Exitoso(reversoDelReverso, "reverso del reverso");
        var netoDebe = await Db(mundo, async db => (await db.AsientosContables.ToListAsync())
            .SelectMany(a => a.Partidas).Where(p => p.CuentaCodigo == "7.9.01").Sum(p => p.Debe - p.Haber));
        Assert.Equal(100m, netoDebe);

        // El cierre contable de la agencia bloquea nuevos asientos y también el reverso de los ya registrados.
        var vigente = await Send(mundo,
            new RegistrarAsientoManual("Diario", Hoy, "E2E antes del cierre", null, u, Par("7.9.01", "7.9.02", 10m)));
        Exitoso(vigente, "asiento antes del cierre");
        var cierre = await Send(mundo, new RegistrarCierreContable(agencia, Hoy, u, "E2E cierre"));
        Exitoso(cierre, "RegistrarCierreContable");

        await Rejected(mundo.Boot, () => Send(mundo,
            new RegistrarAsientoManual("Diario", Hoy, "E2E tras el cierre", null, u, Par("7.9.01", "7.9.02", 1m))),
            "bloqueada por el cierre contable");
        var idVigente = await IdDelAsientoAsync(mundo, vigente.Valor);
        await Rejected(mundo.Boot, () => Send(mundo, new ReversarAsiento(idVigente, "E2E tras el cierre", u)),
            "bloqueada por el cierre contable");

        // Quitar el cierre devuelve la posibilidad de reversar.
        Exitoso(await Send(mundo, new EliminarCierreContable(cierre.Valor, u)), "EliminarCierreContable");
        Exitoso(await Send(mundo, new ReversarAsiento(idVigente, "E2E sin cierre", u)), "reverso sin cierre");
    }

    [Fact]
    public async Task Journey_ReversoDeUnDiaCerrado_SeAsientaEnLaFechaOperativaYNoReescribeElLibroCerrado()
    {
        var mundo = await MundoLogueadoAsync("reverso-dia-cerrado");
        var u = mundo.Usuario;
        Guid agencia = await Db(mundo, db => Task.FromResult(db.Sucursales.First().Id));

        Exitoso(await Send(mundo, new CrearCuentaContable("7", "E2E Clase", false, u)), "cuenta 7");
        Exitoso(await Send(mundo, new CrearCuentaContable("7.9", "E2E Grupo", false, u)), "cuenta 7.9");
        Exitoso(await Send(mundo, new CrearCuentaContable("7.9.01", "E2E Debe", true, u)), "cuenta 7.9.01");
        Exitoso(await Send(mundo, new CrearCuentaContable("7.9.02", "E2E Haber", true, u)), "cuenta 7.9.02");

        var manual = await Send(mundo,
            new RegistrarAsientoManual("Diario", Hoy, "E2E del día que se cierra", null, u, Par("7.9.01", "7.9.02", 40m)));
        Exitoso(manual, "asiento del día");
        Exitoso(await Send(mundo, new RegistrarCierreContable(agencia, Hoy, u, "E2E cierre del día")), "cierre del día");

        // Pasa el día: el error se detecta al siguiente, con el día anterior ya cerrado.
        var siguiente = Hoy.AddDays(1);
        FijarFecha(mundo, siguiente);

        var id = await IdDelAsientoAsync(mundo, manual.Valor);
        var reverso = await Send(mundo, new ReversarAsiento(id, "E2E corrección detectada al día siguiente", u));
        Exitoso(reverso, "reverso de un día cerrado");

        var (fechaOriginal, fechaReverso, origenId, reversado) = await Db(mundo, async db =>
        {
            var a = await db.AsientosContables.SingleAsync(x => x.Numero == manual.Valor);
            var r = await db.AsientosContables.SingleAsync(x => x.Numero == reverso.Valor);
            return (a.Fecha, r.Fecha, r.AsientoOrigenId, a.EsReversado);
        });
        Assert.Equal(Hoy, fechaOriginal);        // el libro cerrado no se reescribe
        Assert.Equal(siguiente, fechaReverso);   // la corrección va en el día abierto
        Assert.Equal(id, origenId);              // y referencia al asiento original
        Assert.True(reversado);

        // El neto de la cuenta queda en cero: el original y su reverso se anulan.
        var neto = await Db(mundo, async db => (await db.AsientosContables.ToListAsync())
            .SelectMany(a => a.Partidas).Where(p => p.CuentaCodigo == "7.9.01").Sum(p => p.Debe - p.Haber));
        Assert.Equal(0m, neto);
    }

    [Fact]
    public async Task Journey_AsientoDeUnaOperacion_NoSeReversaYElLibroCuadraConLaLibreta()
    {
        var mundo = await MundoLogueadoAsync("operacion");
        var u = mundo.Usuario;

        var producto = await Send(mundo, new CrearProductoAhorro("E2E Vista Libro", "Vista", 12m, u, NombreCorto: "T001"));
        Exitoso(producto, "CrearProductoAhorro");
        var socioId = await SocioActivoAsync(mundo, "1101010104");
        var turnoId = await TurnoAbiertoAsync(mundo, 20000m);
        Guid efectivoId = await Db(mundo, db => Task.FromResult(db.MediosPago.First(m => m.EsEfectivo).Id));
        var cuenta = await Send(mundo, new AbrirCuentaAhorro(socioId, producto.Valor, u,
            DepositoInicial: 1000m, MedioPagoId: efectivoId, TurnoId: turnoId));
        Exitoso(cuenta, "AbrirCuentaAhorro");

        var (id, origen) = await Db(mundo, async db =>
        {
            var a = (await db.AsientosContables.Where(x => x.OrigenId == cuenta.Valor).ToListAsync())
                .OrderBy(x => x.Numero).First();
            return (a.Id, a.Origen);
        });
        Assert.Equal("AHORRO_DEPOSITO", origen);

        var rechazo = await Rejected(mundo.Boot, () => Send(mundo, new ReversarAsiento(id, "E2E corregir depósito", u)),
            "solo se reversan los asientos manuales");
        Assert.Contains("AHORRO_DEPOSITO", rechazo.Errores[0].Mensaje);

        // El rechazo no tocó el libro: el control contable de ahorros sigue igual a la suma de las libretas.
        var (libretas, control) = await Db(mundo, async db =>
        {
            var saldos = (await db.CuentasAhorro.ToListAsync()).Sum(c => c.Saldo);
            var libro = (await db.AsientosContables.ToListAsync())
                .SelectMany(a => a.Partidas).Where(p => p.CuentaCodigo == "2.1.01.35.05").Sum(p => p.Haber - p.Debe);
            return (saldos, libro);
        });
        Assert.Equal(1000m, libretas);
        Assert.Equal(libretas, control);
    }
}
