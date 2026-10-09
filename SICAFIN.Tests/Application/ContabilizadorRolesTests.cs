using NSubstitute;
using SICAFIN.Application.Contabilidad;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Tests.Application;

/// <summary>
/// Contabilización por rol de producto o actividad financiera (ahorro): el canal de pago elige la cuenta de fondos
/// y el asiento queda balanceado. Sin asiento no hay movimiento: cualquier fallo rechaza y nunca deja dinero sin registrar.
/// </summary>
public sealed class ContabilizadorRolesTests
{
    private static readonly Guid Producto = Guid.CreateVersion7();
    private static readonly Guid Ventanilla = Guid.CreateVersion7();
    private static readonly Guid Sucursal = Guid.CreateVersion7();
    private static readonly DateOnly Fecha = new(2026, 10, 9);

    private static IMapeoRolProductoRepositorio MapeosConfigurados() =>
        ContabilidadPruebas.MapeosRol(
            MapeoRolProducto.Crear(Producto, RolContableAhorro.ReferenciaFondos, "1.1.01.05.05", Ventanilla),
            MapeoRolProducto.Crear(Producto, RolContableAhorro.ReferenciaFondos, "1.1.01.05.10"),
            MapeoRolProducto.Crear(Producto, RolContableAhorro.Control, "2.1.01.35.05"));

    [Fact]
    public async Task DepositoConCanal_DebitaLaCuentaDelCanalYAcreditaElControl()
    {
        var asientos = ContabilidadPruebas.Asientos();

        var r = await Depositar(asientos, MapeosConfigurados(), Ventanilla, 100m);

        Assert.True(r.EsExitoso, MensajesDe(r));
        Assert.True(r.Valor is > 0, "el asiento debe quedar numerado");
        await asientos.Received(1).AgregarAsync(
            Arg.Is<AsientoContable>(a =>
                a.EstaBalanceado &&
                a.Partidas.Any(p => p.CuentaCodigo == "1.1.01.05.05" && p.Debe == 100m && p.Haber == 0m) &&
                a.Partidas.Any(p => p.CuentaCodigo == "2.1.01.35.05" && p.Haber == 100m && p.Debe == 0m)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DepositoSinCanalConfigurado_UsaLaCuentaPorDefectoDeFondos()
    {
        var asientos = ContabilidadPruebas.Asientos();
        var mapeos = ContabilidadPruebas.MapeosRol(
            MapeoRolProducto.Crear(Producto, RolContableAhorro.ReferenciaFondos, "1.1.01.05.10"),
            MapeoRolProducto.Crear(Producto, RolContableAhorro.Control, "2.1.01.35.05"));

        var r = await Depositar(asientos, mapeos, Ventanilla, 50m);

        Assert.True(r.EsExitoso, MensajesDe(r));
        await asientos.Received(1).AgregarAsync(
            Arg.Is<AsientoContable>(a => a.Partidas.Any(p => p.CuentaCodigo == "1.1.01.05.10" && p.Debe == 50m)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RetiroPorCanal_DebitaElControlYAcreditaLaCuentaDelCanal()
    {
        var asientos = ContabilidadPruebas.Asientos();

        var r = await Contabilizar(asientos, MapeosConfigurados(), ContabilidadPruebas.Actividades(),
            RolContableAhorro.Control, RolContableAhorro.ReferenciaFondos, Ventanilla, 40m);

        Assert.True(r.EsExitoso, MensajesDe(r));
        await asientos.Received(1).AgregarAsync(
            Arg.Is<AsientoContable>(a =>
                a.EstaBalanceado &&
                a.Partidas.Any(p => p.CuentaCodigo == "2.1.01.35.05" && p.Debe == 40m) &&
                a.Partidas.Any(p => p.CuentaCodigo == "1.1.01.05.05" && p.Haber == 40m)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task TransferenciaEntreCuentas_UsaLaActividadFinancieraComoLadoDelAsiento()
    {
        // Fineract: un depósito por transferencia debita LIABILITY_TRANSFER y acredita SAVINGS_CONTROL.
        var asientos = ContabilidadPruebas.Asientos();
        var actividades = ContabilidadPruebas.Actividades(
            MapeoActividadFinanciera.Crear(ActividadFinanciera.PasivoTransferencia, "2.5.90.90.10"));

        var r = await Contabilizar(asientos, MapeosConfigurados(), actividades,
            ActividadFinanciera.PasivoTransferencia, RolContableAhorro.Control, Guid.Empty, 75m);

        Assert.True(r.EsExitoso, MensajesDe(r));
        await asientos.Received(1).AgregarAsync(
            Arg.Is<AsientoContable>(a =>
                a.EstaBalanceado &&
                a.Partidas.Any(p => p.CuentaCodigo == "2.5.90.90.10" && p.Debe == 75m) &&
                a.Partidas.Any(p => p.CuentaCodigo == "2.1.01.35.05" && p.Haber == 75m)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ActividadSinCuenta_RechazaYNoAsientaNada()
    {
        var asientos = ContabilidadPruebas.Asientos();

        var r = await Contabilizar(asientos, MapeosConfigurados(), ContabilidadPruebas.Actividades(),
            ActividadFinanciera.PasivoTransferencia, RolContableAhorro.Control, Guid.Empty, 75m);

        Assert.False(r.EsExitoso);
        Assert.Equal("BUSINESS_RULE", r.Errores[0].Codigo);
        await asientos.DidNotReceive().AgregarAsync(Arg.Any<AsientoContable>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Reverso_IntercambiaDebitoYCreditoYQuedaBalanceado()
    {
        // Fineract: en un reverso se invierten los lados del asiento original.
        var asientos = ContabilidadPruebas.Asientos();

        var r = await Contabilizar(asientos, MapeosConfigurados(), ContabilidadPruebas.Actividades(),
            RolContableAhorro.ReferenciaFondos, RolContableAhorro.Control, Ventanilla, 100m, invertir: true);

        Assert.True(r.EsExitoso, MensajesDe(r));
        await asientos.Received(1).AgregarAsync(
            Arg.Is<AsientoContable>(a =>
                a.EstaBalanceado &&
                a.Partidas.Any(p => p.CuentaCodigo == "1.1.01.05.05" && p.Haber == 100m && p.Debe == 0m) &&
                a.Partidas.Any(p => p.CuentaCodigo == "2.1.01.35.05" && p.Debe == 100m && p.Haber == 0m)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SinCuentaDeControl_RechazaYNoAsientaNada()
    {
        var asientos = ContabilidadPruebas.Asientos();
        var mapeos = ContabilidadPruebas.MapeosRol(
            MapeoRolProducto.Crear(Producto, RolContableAhorro.ReferenciaFondos, "1.1.01.05.10"));

        var r = await Depositar(asientos, mapeos, Ventanilla, 50m);

        Assert.False(r.EsExitoso);
        Assert.Equal("BUSINESS_RULE", r.Errores[0].Codigo);
        await asientos.DidNotReceive().AgregarAsync(Arg.Any<AsientoContable>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task MontoCero_NoGeneraAsientoNiError()
    {
        var asientos = ContabilidadPruebas.Asientos();

        var r = await Depositar(asientos, MapeosConfigurados(), Ventanilla, 0m);

        Assert.True(r.EsExitoso, MensajesDe(r));
        Assert.Null(r.Valor);
        await asientos.DidNotReceive().AgregarAsync(Arg.Any<AsientoContable>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task FechaBloqueadaPorCierreContable_RechazaSinAsiento()
    {
        var asientos = ContabilidadPruebas.Asientos();

        var r = await Depositar(asientos, MapeosConfigurados(), Ventanilla, 100m, cierres: CierreHasta(new DateOnly(2026, 10, 31)));

        Assert.False(r.EsExitoso);
        Assert.Contains("cierre contable", r.Errores[0].Mensaje);
        await asientos.DidNotReceive().AgregarAsync(Arg.Any<AsientoContable>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CierreContable_BloqueaTambienLaFechaIgualAlCierre()
    {
        // Fineract checkForBranchClosures: se rechaza si la fecha de cierre NO es anterior a la fecha de la operación.
        var asientos = ContabilidadPruebas.Asientos();

        var igual = await Depositar(asientos, MapeosConfigurados(), Ventanilla, 100m, cierres: CierreHasta(Fecha));
        var posterior = await Depositar(asientos, MapeosConfigurados(), Ventanilla, 100m, cierres: CierreHasta(Fecha.AddDays(-1)));

        Assert.False(igual.EsExitoso, "la fecha del cierre inclusive queda bloqueada");
        Assert.True(posterior.EsExitoso, MensajesDe(posterior));
    }

    [Fact]
    public async Task ElCierreSeEvaluaAntesQueLosMapeos()
    {
        // Sin ningún mapeo configurado pero con la fecha cerrada, el motivo que ve el usuario es el cierre.
        var asientos = ContabilidadPruebas.Asientos();

        var r = await Depositar(asientos, ContabilidadPruebas.MapeosRol(), Ventanilla, 100m,
            cierres: CierreHasta(new DateOnly(2026, 10, 31)));

        Assert.False(r.EsExitoso);
        Assert.Contains("cierre contable", r.Errores[0].Mensaje);
    }

    [Fact]
    public async Task PeriodoCerrado_RechazaSinAsiento()
    {
        var asientos = ContabilidadPruebas.Asientos();
        var periodos = Substitute.For<IPeriodoRepositorio>();
        var cerrado = PeriodoContable.Crear(2026, 10);
        cerrado.Cerrar("T");
        periodos.ObtenerAsync(2026, 10, Arg.Any<CancellationToken>()).Returns(cerrado);

        var r = await Depositar(asientos, MapeosConfigurados(), Ventanilla, 100m, periodos: periodos);

        Assert.False(r.EsExitoso);
        Assert.Contains("cerrado", r.Errores[0].Mensaje);
        await asientos.DidNotReceive().AgregarAsync(Arg.Any<AsientoContable>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CuentaMapeadaAgrupadora_RechazaSinAsiento()
    {
        var asientos = ContabilidadPruebas.Asientos();
        var plan = Substitute.For<ICuentaContableRepositorio>();
        plan.ObtenerPorCodigoAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call => CuentaContable.Crear((string)call[0]!, "Cuenta", posteable: (string)call[0]! != "1.1.01.05.05"));

        var r = await Depositar(asientos, MapeosConfigurados(), Ventanilla, 100m, plan: plan);

        Assert.False(r.EsExitoso);
        Assert.Contains("agrupadora", r.Errores[0].Mensaje);
        await asientos.DidNotReceive().AgregarAsync(Arg.Any<AsientoContable>(), Arg.Any<CancellationToken>());
    }

    // ---- Helpers -------------------------------------------------------------

    private static ICierreContableRepositorio CierreHasta(DateOnly fechaCierre)
    {
        var cierres = Substitute.For<ICierreContableRepositorio>();
        cierres.UltimoCierreAsync(Sucursal, Arg.Any<CancellationToken>())
            .Returns(CierreContable.Crear(Sucursal, fechaCierre, "T"));
        return cierres;
    }

    private static Task<Resultado<int?>> Depositar(
        IAsientoRepositorio asientos,
        IMapeoRolProductoRepositorio mapeos,
        Guid medioPagoId,
        decimal monto,
        ICierreContableRepositorio? cierres = null,
        IPeriodoRepositorio? periodos = null,
        ICuentaContableRepositorio? plan = null) =>
        Contabilizar(asientos, mapeos, ContabilidadPruebas.Actividades(),
            RolContableAhorro.ReferenciaFondos, RolContableAhorro.Control, medioPagoId, monto, cierres, periodos, plan);

    private static Task<Resultado<int?>> Contabilizar(
        IAsientoRepositorio asientos,
        IMapeoRolProductoRepositorio mapeos,
        IMapeoActividadFinancieraRepositorio actividades,
        LadoContable ladoDebe,
        LadoContable ladoHaber,
        Guid medioPagoId,
        decimal monto,
        ICierreContableRepositorio? cierres = null,
        IPeriodoRepositorio? periodos = null,
        ICuentaContableRepositorio? plan = null,
        bool invertir = false) =>
        Contabilizador.ContabilizarPorRolesAsync(
            asientos, plan ?? ContabilidadPruebas.Plan(), periodos ?? ContabilidadPruebas.Periodos(), mapeos, actividades,
            cierres, Sucursal, Producto, medioPagoId, ladoDebe, ladoHaber, monto,
            "Movimiento de ahorros", null, "T", Guid.CreateVersion7(), "DEAH", Fecha, CancellationToken.None,
            invertir);

    private static string MensajesDe(Resultado<int?> r) =>
        string.Join("; ", r.Errores.Select(e => e.Mensaje));
}
