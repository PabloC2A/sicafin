using Microsoft.EntityFrameworkCore;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Application.Productos.Consultas;
using SICAFIN.Application.Productos.Dtos;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Tests.Desktop;

/// <summary>
/// Integración de journeys (parte 30): producto de ahorro con nombre corto y términos de Fineract
/// (<c>SavingsProduct</c>) y cuenta que copia esos términos al abrirse, sobre la base real cifrada.
/// </summary>
[Collection("BootstrapLifecycle")]
public sealed class E2EJourneys30Tests : E2EJourneyTest
{
    private static readonly TerminosAhorroDto TerminosCompletos = new(
        Capitalizacion: "Diaria", Abono: "AniversarioTrimestral", MetodoSaldo: "SaldoPromedioDiario", DiasDelAnio: 360,
        BloqueoFrecuencia: 3, BloqueoUnidad: "Meses", ComisionRetiroEnTransferencias: true,
        PermiteSobregiro: true, LimiteSobregiro: 200m, TasaSobregiroAnual: 18m, SaldoMinimoInteresSobregiro: 10m,
        ExigeSaldoMinimo: true, SaldoMinimoRequerido: 20m, PermiteGravamen: true, LimiteGravamen: 500m,
        SaldoMinimoParaInteres: 5m);

    [Fact]
    public async Task Journey_ProductoConTerminos_LaCuentaCopiaYElProductoCambiaSinTocarla()
    {
        var mundo = await MundoLogueadoAsync("terminos-ahorro");
        var u = mundo.Usuario;

        // El nombre corto es obligatorio, como el shortName de Fineract: sin él no se crea nada.
        await Rejected(mundo.Boot, () => Send(mundo,
            new CrearProductoAhorro("E2E Sin corto", "Vista", 2m, u, RetieneImpuesto: false)), "nombre corto");

        var producto = await Send(mundo, new CrearProductoAhorro("E2E Vista Plus", "Vista", 3m, u,
            SaldoMinimoApertura: 50m, RetieneImpuesto: false, NombreCorto: "vplu",
            Terminos: TerminosCompletos, Inactividad: new InactividadAhorroDto(true, 90, 180, 365)));
        Exitoso(producto, "CrearProductoAhorro");

        // Nombre corto repetido (sin distinguir mayúsculas) y términos que se contradicen: se rechazan sin dejar rastro.
        await Rejected(mundo.Boot, () => Send(mundo,
            new CrearProductoAhorro("E2E Otra Vista", "Vista", 2m, u, RetieneImpuesto: false, NombreCorto: "vPlU")),
            "nombre corto");
        await Rejected(mundo.Boot, () => Send(mundo,
            new ActualizarProductoAhorro(producto.Valor, u, Terminos: new TerminosAhorroDto(LimiteSobregiro: 900m))),
            "límite de sobregiro no puede superar");

        var listado = await Send(mundo, new ListarProductosAhorro());
        Exitoso(listado, "ListarProductosAhorro");
        var dto = listado.Valor.Single(p => p.Id == producto.Valor);
        Assert.Equal("VPLU", dto.NombreCorto);
        Assert.Equal(50m, dto.SaldoMinimoApertura);
        Assert.Equal("AniversarioTrimestral", dto.Terminos!.Abono);
        Assert.Equal(360, dto.Terminos.DiasDelAnio);
        Assert.Equal((3, "Meses"), (dto.Terminos.BloqueoFrecuencia, dto.Terminos.BloqueoUnidad));
        Assert.True(dto.Inactividad!.SeguimientoActivo);
        Assert.Equal((90, 180, 365), (dto.Inactividad.DiasAInactiva, dto.Inactividad.DiasADormida, dto.Inactividad.DiasAAbandono));

        // El depósito mínimo de apertura del producto rige al abrir la cuenta.
        var socioA = await SocioActivoAsync(mundo, "1101010104");
        var socioB = await SocioActivoAsync(mundo, "1701234567");
        var turnoId = await TurnoAbiertoAsync(mundo, 20000m);
        Guid efectivoId = await Db(mundo, db => Task.FromResult(db.MediosPago.First(m => m.EsEfectivo).Id));
        await Rejected(mundo.Boot, () => Send(mundo, new AbrirCuentaAhorro(socioA, producto.Valor, u,
            DepositoInicial: 10m, MedioPagoId: efectivoId, TurnoId: turnoId)), "depósito inicial mínimo");

        var cuentaA = await Send(mundo, new AbrirCuentaAhorro(socioA, producto.Valor, u,
            DepositoInicial: 100m, MedioPagoId: efectivoId, TurnoId: turnoId));
        Exitoso(cuentaA, "AbrirCuentaAhorro A");

        // La cuenta guarda la foto de los términos con que se abrió.
        var original = await Db(mundo, async db =>
            (await db.CuentasAhorro.AsNoTracking().SingleAsync(c => c.Id == cuentaA.Valor)).Terminos);
        Assert.Equal(PeriodoCapitalizacion.Diaria, original.Capitalizacion);
        Assert.Equal(PeriodoAbono.AniversarioTrimestral, original.Abono);
        Assert.Equal(360, original.DiasDelAnio);
        Assert.Equal(200m, original.LimiteSobregiro);

        // El producto cambia: la cuenta A conserva su foto y la cuenta B nace con los términos nuevos.
        Exitoso(await Send(mundo, new ActualizarProductoAhorro(producto.Valor, u, SaldoMinimoApertura: 10m,
            Terminos: new TerminosAhorroDto(Abono: "Mensual", PermiteSobregiro: false, DiasDelAnio: 365))),
            "ActualizarProductoAhorro");

        var cuentaB = await Send(mundo, new AbrirCuentaAhorro(socioB, producto.Valor, u,
            DepositoInicial: 20m, MedioPagoId: efectivoId, TurnoId: turnoId));
        Exitoso(cuentaB, "AbrirCuentaAhorro B");

        var (deA, deB, delProducto) = await Db(mundo, async db =>
        {
            var a = await db.CuentasAhorro.AsNoTracking().SingleAsync(c => c.Id == cuentaA.Valor);
            var b = await db.CuentasAhorro.AsNoTracking().SingleAsync(c => c.Id == cuentaB.Valor);
            var p = await db.ProductosAhorro.AsNoTracking().SingleAsync(x => x.Id == producto.Valor);
            return (a.Terminos, b.Terminos, p.Terminos);
        });

        Assert.Equal(original, deA);
        Assert.Equal(PeriodoAbono.AniversarioTrimestral, deA.Abono);
        Assert.True(deA.PermiteSobregiro);

        Assert.Equal(PeriodoAbono.Mensual, deB.Abono);
        Assert.Equal(365, deB.DiasDelAnio);
        Assert.False(deB.PermiteSobregiro);
        Assert.Equal(0m, deB.LimiteSobregiro);
        Assert.Equal(delProducto, deB);
        Assert.Equal(10m, deB.SaldoMinimoApertura);
    }
}
