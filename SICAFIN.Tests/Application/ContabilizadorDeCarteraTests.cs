using NSubstitute;
using SICAFIN.Application.Creditos;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Tests.Application;

/// <summary>
/// Asientos de la cartera por rol del producto: cada lado sale de la cuenta del rol, los fondos del canal de pago
/// prevalecen sobre la cuenta por defecto y un rol sin cuenta rechaza la operación sin dejar asiento.
/// </summary>
public sealed class ContabilizadorDeCarteraTests
{
    private static readonly Guid Producto = Guid.CreateVersion7();
    private static readonly Guid Transferencia = Guid.CreateVersion7();
    private static readonly DateOnly Hoy = new(2026, 2, 6);

    private const string Fondos = "1.1.01.05.05";
    private const string FondosBanco = "1.1.01.10.05";
    private const string Cartera = "1.4.02.05";
    private const string Interes = "5.1.04.20.05";
    private const string Mora = "5.1.04.20.10";
    private const string Comisiones = "5.4.90.05.10";
    private const string AFavor = "2.5.90.90.20";
    private const string Gasto = "4.4.02.05";
    private const string Acumulada = "1.4.99.05";

    private static MapeoRolCredito[] Completos() =>
    [
        MapeoRolCredito.Crear(Producto, RolContableCredito.ReferenciaFondos, Fondos),
        MapeoRolCredito.Crear(Producto, RolContableCredito.CarteraDeCreditos, Cartera),
        MapeoRolCredito.Crear(Producto, RolContableCredito.InteresSobreCreditos, Interes),
        MapeoRolCredito.Crear(Producto, RolContableCredito.InteresDeMora, Mora),
        MapeoRolCredito.Crear(Producto, RolContableCredito.IngresosPorComisiones, Comisiones),
        MapeoRolCredito.Crear(Producto, RolContableCredito.SobrepagoAFavorDelSocio, AFavor),
        MapeoRolCredito.Crear(Producto, RolContableCredito.GastoPorProvision, Gasto),
        MapeoRolCredito.Crear(Producto, RolContableCredito.ProvisionAcumulada, Acumulada),
    ];

    private sealed record Armado(ContabilizadorDeCartera.Contexto Contexto, IAsientoRepositorio Asientos);

    private static Armado Armar(params MapeoRolCredito[] mapeos)
    {
        var asientos = ContabilidadPruebas.Asientos();
        return new Armado(
            new ContabilizadorDeCartera.Contexto(
                asientos, ContabilidadPruebas.Plan(), ContabilidadPruebas.Periodos(),
                ContabilidadPruebas.MapeosRolCredito(mapeos), null),
            asientos);
    }

    private static Task<SICAFIN.Domain.Common.Resultado<int?>> Asentar(
        Armado a, IReadOnlyList<ContabilizadorDeCartera.Renglon> renglones, Guid? canal = null, bool invertir = false) =>
        ContabilizadorDeCartera.AsentarAsync(
            a.Contexto, null, Producto, canal, renglones, "Prueba", "CONTADOR", Guid.CreateVersion7(),
            ContabilizadorDeCartera.OrigenPago, Hoy, CancellationToken.None, invertir);

    private static async Task<AsientoContable> AsientoGuardado(Armado a)
    {
        var llamadas = a.Asientos.ReceivedCalls()
            .Where(c => c.GetMethodInfo().Name == nameof(IAsientoRepositorio.AgregarAsync))
            .Select(c => (AsientoContable)c.GetArguments()[0]!)
            .ToList();
        await Task.CompletedTask;
        return Assert.Single(llamadas);
    }

    [Fact]
    public async Task Desembolso_DebitaLaCarteraYAcreditaLosFondos()
    {
        var a = Armar(Completos());

        var r = await Asentar(a, ContabilizadorDeCartera.Desembolso(1000m));

        Assert.True(r.EsExitoso);
        var asiento = await AsientoGuardado(a);
        Assert.Contains(asiento.Partidas, p => p.CuentaCodigo == Cartera && p.Debe == 1000m);
        Assert.Contains(asiento.Partidas, p => p.CuentaCodigo == Fondos && p.Haber == 1000m);
        Assert.Equal(asiento.TotalDebe, asiento.TotalHaber);
    }

    [Fact]
    public async Task Cobro_RepartePorConceptoYCuadra()
    {
        var a = Armar(Completos());

        var r = await Asentar(a, ContabilizadorDeCartera.Cobro(aCapital: 80m, aInteres: 15m, aMora: 3m, aCargo: 2m));

        Assert.True(r.EsExitoso);
        var asiento = await AsientoGuardado(a);
        Assert.Contains(asiento.Partidas, p => p.CuentaCodigo == Cartera && p.Haber == 80m);
        Assert.Contains(asiento.Partidas, p => p.CuentaCodigo == Interes && p.Haber == 15m);
        Assert.Contains(asiento.Partidas, p => p.CuentaCodigo == Mora && p.Haber == 3m);
        Assert.Contains(asiento.Partidas, p => p.CuentaCodigo == Comisiones && p.Haber == 2m);
        Assert.Equal(100m, asiento.Partidas.Where(p => p.CuentaCodigo == Fondos).Sum(p => p.Debe));
        Assert.Equal(asiento.TotalDebe, asiento.TotalHaber);
    }

    [Fact]
    public async Task Cobro_SinMora_NoGeneraPartidaDeMoraNiExigeSuRol()
    {
        // Un renglón sin monto no se asienta, así que su rol no se consulta.
        var sinMora = Completos().Where(m => m.Rol != RolContableCredito.InteresDeMora).ToArray();
        var a = Armar(sinMora);

        var r = await Asentar(a, ContabilizadorDeCartera.Cobro(80m, 15m, 0m, 0m));

        Assert.True(r.EsExitoso, string.Join(" | ", r.Errores.Select(e => e.Mensaje)));
        Assert.DoesNotContain((await AsientoGuardado(a)).Partidas, p => p.CuentaCodigo == Mora);
    }

    [Fact]
    public async Task RolSinCuenta_RechazaNombrandoElRol_SinAsiento()
    {
        var sinCartera = Completos().Where(m => m.Rol != RolContableCredito.CarteraDeCreditos).ToArray();
        var a = Armar(sinCartera);

        var r = await Asentar(a, ContabilizadorDeCartera.Desembolso(1000m));

        Assert.False(r.EsExitoso);
        Assert.Contains("cartera de créditos", r.Errores[0].Mensaje);
        await a.Asientos.DidNotReceive().AgregarAsync(Arg.Any<AsientoContable>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SinNingunRol_NoHayRespaldoGlobal()
    {
        var a = Armar();

        var r = await Asentar(a, ContabilizadorDeCartera.Cobro(80m, 0m, 0m, 0m));

        Assert.False(r.EsExitoso);
        Assert.Contains("El producto de crédito no tiene cuenta contable", r.Errores[0].Mensaje);
        await a.Asientos.DidNotReceive().AgregarAsync(Arg.Any<AsientoContable>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Fondos_LaCuentaDelCanalPrevaleceYElRestoUsaLaDelProducto()
    {
        var a = Armar([.. Completos(), MapeoRolCredito.Crear(
            Producto, RolContableCredito.ReferenciaFondos, FondosBanco, Transferencia)]);

        await Asentar(a, ContabilizadorDeCartera.Cobro(80m, 0m, 0m, 0m), Transferencia);

        var asiento = await AsientoGuardado(a);
        Assert.Contains(asiento.Partidas, p => p.CuentaCodigo == FondosBanco && p.Debe == 80m);
        Assert.DoesNotContain(asiento.Partidas, p => p.CuentaCodigo == Fondos);
        Assert.Contains(asiento.Partidas, p => p.CuentaCodigo == Cartera && p.Haber == 80m);
    }

    [Fact]
    public async Task Fondos_CanalSinCuentaPropia_UsaLaDelProducto()
    {
        var a = Armar(Completos());

        await Asentar(a, ContabilizadorDeCartera.Desembolso(500m), Transferencia);

        Assert.Contains((await AsientoGuardado(a)).Partidas, p => p.CuentaCodigo == Fondos && p.Haber == 500m);
    }

    [Fact]
    public async Task Reverso_IntercambiaDebitoYCredito()
    {
        var a = Armar(Completos());

        await Asentar(a, ContabilizadorDeCartera.Cobro(80m, 20m, 0m, 0m), invertir: true);

        var asiento = await AsientoGuardado(a);
        Assert.Contains(asiento.Partidas, p => p.CuentaCodigo == Cartera && p.Debe == 80m);
        Assert.Contains(asiento.Partidas, p => p.CuentaCodigo == Interes && p.Debe == 20m);
        Assert.Equal(100m, asiento.Partidas.Where(p => p.CuentaCodigo == Fondos).Sum(p => p.Haber));
        Assert.Equal(asiento.TotalDebe, asiento.TotalHaber);
    }

    [Fact]
    public async Task Sobrepago_VaAlPasivoAFavorDelSocio()
    {
        var a = Armar(Completos());

        await Asentar(a, ContabilizadorDeCartera.Sobrepago(12.50m));

        var asiento = await AsientoGuardado(a);
        Assert.Contains(asiento.Partidas, p => p.CuentaCodigo == Fondos && p.Debe == 12.50m);
        Assert.Contains(asiento.Partidas, p => p.CuentaCodigo == AFavor && p.Haber == 12.50m);
    }

    [Fact]
    public async Task Provision_DebitaElGastoYAcreditaLaAcumulada_YSuLiberacionLoInvierte()
    {
        var a = Armar(Completos());
        await Asentar(a, ContabilizadorDeCartera.Provision(30m));
        var generada = await AsientoGuardado(a);

        var b = Armar(Completos());
        await Asentar(b, ContabilizadorDeCartera.Provision(30m), invertir: true);
        var liberada = await AsientoGuardado(b);

        Assert.Contains(generada.Partidas, p => p.CuentaCodigo == Gasto && p.Debe == 30m);
        Assert.Contains(generada.Partidas, p => p.CuentaCodigo == Acumulada && p.Haber == 30m);
        Assert.Contains(liberada.Partidas, p => p.CuentaCodigo == Gasto && p.Haber == 30m);
        Assert.Contains(liberada.Partidas, p => p.CuentaCodigo == Acumulada && p.Debe == 30m);
    }

    [Fact]
    public async Task TodosLosRenglonesEnCero_NoAsientaNada()
    {
        var a = Armar();

        var r = await Asentar(a, ContabilizadorDeCartera.Cobro(0m, 0m, 0m, 0m));

        Assert.True(r.EsExitoso);
        Assert.Null(r.Valor);
        await a.Asientos.DidNotReceive().AgregarAsync(Arg.Any<AsientoContable>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CuentaDelRolInexistenteOAgrupadora_RechazaSinAsiento()
    {
        var asientos = ContabilidadPruebas.Asientos();
        var plan = Substitute.For<ICuentaContableRepositorio>();
        plan.ObtenerPorCodigoAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call => (string)call[0]! == Cartera
                ? CuentaContable.Crear(Cartera, "Cartera", posteable: false)
                : CuentaContable.Crear((string)call[0]!, "Cuenta", true));
        var contexto = new ContabilizadorDeCartera.Contexto(
            asientos, plan, ContabilidadPruebas.Periodos(), ContabilidadPruebas.MapeosRolCredito(Completos()), null);

        var r = await ContabilizadorDeCartera.AsentarAsync(
            contexto, null, Producto, null, ContabilizadorDeCartera.Desembolso(100m), "Prueba", "CONTADOR",
            Guid.CreateVersion7(), ContabilizadorDeCartera.OrigenDesembolso, Hoy, CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Contains("es agrupadora", r.Errores[0].Mensaje);
        await asientos.DidNotReceive().AgregarAsync(Arg.Any<AsientoContable>(), Arg.Any<CancellationToken>());
    }
}
