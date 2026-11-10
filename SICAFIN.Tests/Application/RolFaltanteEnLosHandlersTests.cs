using NSubstitute;
using SICAFIN.Application.Aportes.Comandos;
using SICAFIN.Application.Aportes.Handlers;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Ahorros.Handlers;
using SICAFIN.Application.Common;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Application.Creditos.Handlers;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Aportes;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Tests.Application;

/// <summary>
/// Cada operación que mueve dinero exige un rol contable concreto. Los dobles permisivos de las demás pruebas contestan
/// cualquier rol, así que aquí cada caso corre dos veces: con todos los roles (debe pasar) y sin el que la operación
/// dice exigir (debe rechazarse nombrándolo, sin asiento y sin guardar). Si un handler dejara de pedir su rol, o pidiera
/// otro, el caso con el rol faltante pasaría y la prueba lo delataría.
/// </summary>
public sealed class RolFaltanteEnLosHandlersTests
{
    private const string Usuario = "CAJERO1";
    private static readonly DateOnly Hoy = new(2026, 9, 23);

    private static IUnitOfWork Uow()
    {
        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
        return uow;
    }

    private static IFechaOperativa Fecha(DateOnly hoy)
    {
        var f = Substitute.For<IFechaOperativa>();
        f.Hoy.Returns(hoy);
        return f;
    }

    private sealed record Ventana(IMedioPagoRepositorio Medios, ITurnoCajaRepositorio Turnos, TurnoCaja Turno, MedioPago Efectivo);

    private static Ventana Caja()
    {
        var efectivo = MedioPago.Crear("Efectivo", esEfectivo: true, orden: 1);
        var turno = TurnoCaja.Abrir(Guid.CreateVersion7(), Guid.CreateVersion7(), 5000m, Usuario);
        var medios = Substitute.For<IMedioPagoRepositorio>();
        medios.ObtenerPorIdAsync(efectivo.Id, Arg.Any<CancellationToken>()).Returns(efectivo);
        var turnos = Substitute.For<ITurnoCajaRepositorio>();
        turnos.ObtenerPorIdAsync(turno.Id, Arg.Any<CancellationToken>()).Returns(turno);
        return new Ventana(medios, turnos, turno, efectivo);
    }

    private static async Task SinAsientoNiGuardado(IAsientoRepositorio asientos, IUnitOfWork uow)
    {
        await asientos.DidNotReceive().AgregarAsync(Arg.Any<AsientoContable>(), Arg.Any<CancellationToken>());
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    // ---- Ahorro ----------------------------------------------------------------------------------

    private static async Task<(Resultado<Guid> Resultado, IAsientoRepositorio Asientos, IUnitOfWork Uow)> Depositar(
        IMapeoRolProductoRepositorio roles)
    {
        var caja = Caja();
        var cuenta = CuentaAhorro.Abrir("AHO-01-000101", Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), 2m, Hoy);
        var cuentas = Substitute.For<ICuentaAhorroRepositorio>();
        cuentas.ObtenerPorIdAsync(cuenta.Id, Arg.Any<CancellationToken>()).Returns(cuenta);
        var asientos = ContabilidadPruebas.Asientos();
        var uow = Uow();

        var handler = new DepositarAhorroHandler(cuentas, caja.Medios, caja.Turnos, asientos,
            ContabilidadPruebas.Plan(), ContabilidadPruebas.Periodos(), roles,
            Substitute.For<ICierreContableRepositorio>(), uow, Fecha(Hoy));
        var r = await handler.Handle(
            new DepositarAhorro(cuenta.Id, 100m, caja.Efectivo.Id, Usuario, caja.Turno.Id), CancellationToken.None);
        return (r, asientos, uow);
    }

    [Fact]
    public async Task Deposito_ConTodosLosRoles_SeAsienta()
    {
        var (r, asientos, _) = await Depositar(ContabilidadPruebas.RolesDeAhorroSin());

        Assert.True(r.EsExitoso, string.Join(" | ", r.Errores.Select(e => e.Mensaje)));
        await asientos.Received(1).AgregarAsync(Arg.Any<AsientoContable>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Deposito_SinElRolDeControl_SeRechazaNombrandoloSinAsientoNiGuardado()
    {
        var (r, asientos, uow) = await Depositar(ContabilidadPruebas.RolesDeAhorroSin(RolContableAhorro.Control));

        Assert.False(r.EsExitoso);
        Assert.Contains(RolContableAhorro.Control.Nombre(), r.Errores[0].Mensaje);
        await SinAsientoNiGuardado(asientos, uow);
    }

    [Fact]
    public async Task Deposito_SinElRolDeFondos_SeRechaza()
    {
        var (r, asientos, uow) = await Depositar(
            ContabilidadPruebas.RolesDeAhorroSin(RolContableAhorro.ReferenciaFondos));

        Assert.False(r.EsExitoso);
        Assert.Contains(RolContableAhorro.ReferenciaFondos.Nombre(), r.Errores[0].Mensaje);
        await SinAsientoNiGuardado(asientos, uow);
    }

    private static async Task<(Resultado<Guid> Resultado, IAsientoRepositorio Asientos, IUnitOfWork Uow)> Retirar(
        IMapeoRolProductoRepositorio roles, decimal monto)
    {
        var caja = Caja();
        var cuenta = CuentaAhorro.Abrir("AHO-01-000102", Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), 2m, Hoy,
            terminos: TerminosAhorro.Crear(permiteSobregiro: true, limiteSobregiro: 100m));
        cuenta.Depositar(50m, Hoy, Usuario);
        var cuentas = Substitute.For<ICuentaAhorroRepositorio>();
        cuentas.ObtenerPorIdAsync(cuenta.Id, Arg.Any<CancellationToken>()).Returns(cuenta);
        var asientos = ContabilidadPruebas.Asientos();
        var uow = Uow();

        var handler = new RetirarAhorroHandler(cuentas, caja.Medios, caja.Turnos, asientos,
            ContabilidadPruebas.Plan(), ContabilidadPruebas.Periodos(), roles,
            Substitute.For<ICargoRepositorio>(), Substitute.For<ICargoCuentaAhorroRepositorio>(),
            Substitute.For<ICierreContableRepositorio>(), uow, Fecha(Hoy));
        var r = await handler.Handle(
            new RetirarAhorro(cuenta.Id, monto, caja.Efectivo.Id, Usuario, caja.Turno.Id), CancellationToken.None);
        return (r, asientos, uow);
    }

    [Fact]
    public async Task Retiro_QueCaeEnSobregiro_ConTodosLosRoles_SeAsienta()
    {
        var (r, _, _) = await Retirar(ContabilidadPruebas.RolesDeAhorroSin(), 120m);

        Assert.True(r.EsExitoso, string.Join(" | ", r.Errores.Select(e => e.Mensaje)));
    }

    [Fact]
    public async Task Retiro_QueCaeEnSobregiro_SinElControlDeSobregiro_SeRechaza()
    {
        var (r, asientos, uow) = await Retirar(
            ContabilidadPruebas.RolesDeAhorroSin(RolContableAhorro.ControlSobregiro), 120m);

        Assert.False(r.EsExitoso);
        Assert.Contains(RolContableAhorro.ControlSobregiro.Nombre(), r.Errores[0].Mensaje);
        await SinAsientoNiGuardado(asientos, uow);
    }

    [Fact]
    public async Task Retiro_QueNoLlegaASobregiro_NoExigeElControlDeSobregiro()
    {
        var (r, _, _) = await Retirar(ContabilidadPruebas.RolesDeAhorroSin(RolContableAhorro.ControlSobregiro), 30m);

        Assert.True(r.EsExitoso, string.Join(" | ", r.Errores.Select(e => e.Mensaje)));
    }

    // ---- Crédito ---------------------------------------------------------------------------------

    private static Credito CreditoAprobado()
    {
        var credito = Credito.Solicitar("CRE-01-000001", Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), null, 18m, 6m, 100m, 5000m, 24, requiereGarante: false,
            1200m, 12, new DateOnly(2026, 1, 5));
        credito.Aprobar("GERENTE1", new DateOnly(2026, 1, 6));
        return credito;
    }

    private static async Task<(Resultado<Guid> Resultado, IAsientoRepositorio Asientos, IUnitOfWork Uow)> Desembolsar(
        IMapeoRolCreditoRepositorio roles)
    {
        var caja = Caja();
        var credito = CreditoAprobado();
        var creditos = Substitute.For<ICreditoRepositorio>();
        creditos.ObtenerPorIdAsync(credito.Id, Arg.Any<CancellationToken>()).Returns(credito);
        var asientos = ContabilidadPruebas.Asientos();
        var uow = Uow();

        var handler = new DesembolsarCreditoHandler(creditos, caja.Medios, caja.Turnos, asientos,
            ContabilidadPruebas.Plan(), ContabilidadPruebas.Periodos(), roles, uow, Fecha(new DateOnly(2026, 1, 7)));
        var r = await handler.Handle(
            new DesembolsarCredito(credito.Id, caja.Efectivo.Id, Usuario, caja.Turno.Id), CancellationToken.None);
        return (r, asientos, uow);
    }

    [Fact]
    public async Task Desembolso_ConTodosLosRoles_SeAsienta()
    {
        var (r, _, _) = await Desembolsar(ContabilidadPruebas.RolesDeCreditoSin());

        Assert.True(r.EsExitoso, string.Join(" | ", r.Errores.Select(e => e.Mensaje)));
    }

    [Fact]
    public async Task Desembolso_SinLaCartera_SeRechazaNombrandolaSinAsientoNiGuardado()
    {
        var (r, asientos, uow) = await Desembolsar(
            ContabilidadPruebas.RolesDeCreditoSin(RolContableCredito.CarteraDeCreditos));

        Assert.False(r.EsExitoso);
        Assert.Contains(RolContableCredito.CarteraDeCreditos.Nombre(), r.Errores[0].Mensaje);
        await SinAsientoNiGuardado(asientos, uow);
    }

    private static Credito CreditoActivo()
    {
        var credito = Credito.Solicitar("CRE-01-000002", Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), null, 12m, 18m, 100m, 5000m, 12, requiereGarante: false,
            1200m, 12, new DateOnly(2026, 1, 5));
        credito.Aprobar("GERENTE1", new DateOnly(2026, 1, 6));
        credito.Desembolsar("CAJERO1", new DateOnly(2026, 1, 6));
        credito.LimpiarEventos();
        return credito;
    }

    private static async Task<(Resultado<Guid> Resultado, IAsientoRepositorio Asientos, IUnitOfWork Uow, Credito Credito)>
        PagarCuotaVencida(IMapeoRolCreditoRepositorio roles)
    {
        var caja = Caja();
        var credito = CreditoActivo();
        var creditos = Substitute.For<ICreditoRepositorio>();
        creditos.ObtenerPorIdAsync(credito.Id, Arg.Any<CancellationToken>()).Returns(credito);
        var asientos = ContabilidadPruebas.Asientos();
        var uow = Uow();

        // Dos meses después del vencimiento de la primera cuota: el pago incluye interés de mora.
        var handler = new PagarCuotaHandler(creditos, caja.Medios, caja.Turnos, asientos,
            ContabilidadPruebas.Plan(), ContabilidadPruebas.Periodos(), roles, uow, Fecha(new DateOnly(2026, 4, 20)));
        var r = await handler.Handle(
            new PagarCuota(credito.Id, credito.Cuotas[0].Total + 200m, caja.Efectivo.Id, Usuario, caja.Turno.Id),
            CancellationToken.None);
        return (r, asientos, uow, credito);
    }

    [Fact]
    public async Task CuotaVencida_ConTodosLosRoles_SeCobraConMora()
    {
        var (r, asientos, _, _) = await PagarCuotaVencida(ContabilidadPruebas.RolesDeCreditoSin());

        Assert.True(r.EsExitoso, string.Join(" | ", r.Errores.Select(e => e.Mensaje)));
        await asientos.Received().AgregarAsync(
            Arg.Is<AsientoContable>(a => a.Partidas.Count >= 5), Arg.Any<CancellationToken>()); // fondos, capital, interés, mora…
    }

    [Fact]
    public async Task CuotaVencida_SinElRolDeMora_SeRechazaNombrandoloSinAsientoNiGuardado()
    {
        var (r, asientos, uow, _) = await PagarCuotaVencida(
            ContabilidadPruebas.RolesDeCreditoSin(RolContableCredito.InteresDeMora));

        Assert.False(r.EsExitoso);
        Assert.Contains(RolContableCredito.InteresDeMora.Nombre(), r.Errores[0].Mensaje);
        await SinAsientoNiGuardado(asientos, uow);
    }

    // ---- Excedentes ------------------------------------------------------------------------------

    private static async Task<(Resultado<int> Resultado, IAsientoRepositorio Asientos, IUnitOfWork Uow)> Distribuir(
        params MapeoActividadFinanciera[] actividades)
    {
        var cuenta = CuentaAporte.Abrir("APO-01-000031", Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), 10m, Hoy);
        cuenta.Comprar(10, Usuario);
        var cuentas = Substitute.For<ICuentaAporteRepositorio>();
        cuentas.ListarActivasAsync(Arg.Any<CancellationToken>()).Returns(new List<CuentaAporte> { cuenta });
        var asientos = ContabilidadPruebas.Asientos();
        var uow = Uow();

        var handler = new DistribuirExcedentesHandler(cuentas, asientos, ContabilidadPruebas.Plan(),
            ContabilidadPruebas.Periodos(), ContabilidadPruebas.Actividades(actividades),
            Substitute.For<ICierreContableRepositorio>(), uow, Fecha(Hoy));
        var r = await handler.Handle(new DistribuirExcedentes(2025, 500m, "CONTADOR"), CancellationToken.None);
        return (r, asientos, uow);
    }

    private static MapeoActividadFinanciera Por(ActividadFinanciera actividad) =>
        MapeoActividadFinanciera.Crear(actividad, actividad == ActividadFinanciera.DividendosPorPagar
            ? "2.5.90.05.10" : "3.4.01.05.05");

    [Fact]
    public async Task Excedentes_ConLasDosActividades_SeDeclaran()
    {
        var (r, asientos, _) = await Distribuir(
            Por(ActividadFinanciera.ExcedentesPorDistribuir), Por(ActividadFinanciera.DividendosPorPagar));

        Assert.True(r.EsExitoso, string.Join(" | ", r.Errores.Select(e => e.Mensaje)));
        await asientos.Received(1).AgregarAsync(Arg.Any<AsientoContable>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Excedentes_SinDividendosPorPagar_SeRechazaNombrandolaSinAsientoNiGuardado()
    {
        var (r, asientos, uow) = await Distribuir(Por(ActividadFinanciera.ExcedentesPorDistribuir));

        Assert.False(r.EsExitoso);
        Assert.Contains(nameof(ActividadFinanciera.DividendosPorPagar), r.Errores[0].Mensaje);
        await SinAsientoNiGuardado(asientos, uow);
    }
}
