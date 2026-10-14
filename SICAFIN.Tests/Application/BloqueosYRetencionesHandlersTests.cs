using NSubstitute;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Ahorros.Handlers;
using SICAFIN.Application.Ahorros.Validadores;
using SICAFIN.Application.Common;
using SICAFIN.Domain.Ahorros;

namespace SICAFIN.Tests.Application;

/// <summary>
/// Comandos de bloqueo y de retención de fondos: la cuenta debe existir, las reglas del dominio llegan como regla de
/// negocio sin guardar nada, y las fechas son la fecha operativa.
/// </summary>
public sealed class BloqueosYRetencionesHandlersTests
{
    private static readonly DateOnly Hoy = new(2026, 10, 14);
    private const string Usuario = "GERENTE1";

    private sealed class Entorno
    {
        public ICuentaAhorroRepositorio Cuentas { get; } = Substitute.For<ICuentaAhorroRepositorio>();
        public IUnitOfWork Uow { get; } = Substitute.For<IUnitOfWork>();
        public IFechaOperativa Fecha { get; } = Substitute.For<IFechaOperativa>();
        public CuentaAhorro Cuenta { get; }

        public Entorno(decimal saldo = 500m)
        {
            Fecha.Hoy.Returns(Hoy);
            Uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
            Cuenta = CuentaAhorro.Abrir("AHO-01-000701", Guid.CreateVersion7(), Guid.CreateVersion7(),
                Guid.CreateVersion7(), 2m, Hoy);
            if (saldo > 0)
                Cuenta.Depositar(saldo, Hoy, "CAJERO1");
            Cuentas.ObtenerPorIdAsync(Cuenta.Id, Arg.Any<CancellationToken>()).Returns(Cuenta);
        }
    }

    [Fact]
    public async Task Bloquear_UnaCuentaQueNoExiste_EsNoEncontrada()
    {
        var e = new Entorno();
        var handler = new BloquearCuentaAhorroHandler(e.Cuentas, e.Uow);

        var r = await handler.Handle(
            new BloquearCuentaAhorro(Guid.CreateVersion7(), "Total", "Orden", Usuario), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("NOT_FOUND", r.Errores[0].Codigo);
        await e.Uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Bloquear_AceptaElAlcanceSinImportarMayusculas_YGuarda()
    {
        var e = new Entorno();
        var handler = new BloquearCuentaAhorroHandler(e.Cuentas, e.Uow);

        var r = await handler.Handle(
            new BloquearCuentaAhorro(e.Cuenta.Id, "creditos", "Orden judicial", Usuario), CancellationToken.None);

        Assert.True(r.EsExitoso, string.Join(" | ", r.Errores.Select(x => x.Mensaje)));
        Assert.True(e.Cuenta.BloqueoDeCreditos);
        Assert.Equal(Usuario, e.Cuenta.ModificadoPor);
        await e.Uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Bloquear_DosVeces_LaSegundaEsReglaDeNegocioYNoGuarda()
    {
        var e = new Entorno();
        var handler = new BloquearCuentaAhorroHandler(e.Cuentas, e.Uow);
        await handler.Handle(new BloquearCuentaAhorro(e.Cuenta.Id, "Debitos", "Orden", Usuario), CancellationToken.None);
        e.Uow.ClearReceivedCalls();

        var r = await handler.Handle(
            new BloquearCuentaAhorro(e.Cuenta.Id, "Debitos", "Otra", Usuario), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("BUSINESS_RULE", r.Errores[0].Codigo);
        await e.Uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Desbloquear_SinBloqueo_EsReglaDeNegocio()
    {
        var e = new Entorno();
        var handler = new DesbloquearCuentaAhorroHandler(e.Cuentas, e.Uow);

        var r = await handler.Handle(
            new DesbloquearCuentaAhorro(e.Cuenta.Id, "Total", Usuario), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Contains("no está bloqueada totalmente", r.Errores[0].Mensaje);
    }

    [Fact]
    public async Task Retener_FechaConLaFechaOperativa_YDevuelveElIdDeLaRetencion()
    {
        var e = new Entorno();
        var handler = new RetenerFondosCuentaAhorroHandler(e.Cuentas, e.Uow, e.Fecha);

        var r = await handler.Handle(
            new RetenerFondosCuentaAhorro(e.Cuenta.Id, 120m, "Garantía", Usuario), CancellationToken.None);

        Assert.True(r.EsExitoso, string.Join(" | ", r.Errores.Select(x => x.Mensaje)));
        var retencion = Assert.Single(e.Cuenta.Retenciones);
        Assert.Equal(r.Valor, retencion.Id);
        Assert.Equal(Hoy, retencion.Fecha);
        Assert.Equal(380m, e.Cuenta.SaldoDisponible);
    }

    [Fact]
    public async Task Retener_MasDeLoDisponible_NoGuarda()
    {
        var e = new Entorno(saldo: 100m);
        var handler = new RetenerFondosCuentaAhorroHandler(e.Cuentas, e.Uow, e.Fecha);

        var r = await handler.Handle(
            new RetenerFondosCuentaAhorro(e.Cuenta.Id, 101m, "Garantía", Usuario), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Empty(e.Cuenta.Retenciones);
        await e.Uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Liberar_UnaRetencionQueNoExiste_EsReglaDeNegocio()
    {
        var e = new Entorno();
        var handler = new LiberarFondosCuentaAhorroHandler(e.Cuentas, e.Uow, e.Fecha);

        var r = await handler.Handle(
            new LiberarFondosCuentaAhorro(e.Cuenta.Id, Guid.CreateVersion7(), Usuario), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Contains("no pertenece a esta cuenta", r.Errores[0].Mensaje);
    }

    // ---- Validadores --------------------------------------------------------------------------------

    [Theory]
    [InlineData("Creditos", "Orden", true)]
    [InlineData("total", "Orden", true)]
    [InlineData("Parcial", "Orden", false)]
    [InlineData("", "Orden", false)]
    [InlineData("Total", "", false)]
    public void BloquearValidador_ExigeAlcanceValidoYMotivo(string alcance, string motivo, bool valido)
    {
        var r = new BloquearCuentaAhorroValidator().Validate(
            new BloquearCuentaAhorro(Guid.CreateVersion7(), alcance, motivo, Usuario));

        Assert.Equal(valido, r.IsValid);
    }

    [Fact]
    public void BloquearValidador_RechazaUnMotivoDeMasDe100Caracteres()
    {
        var r = new BloquearCuentaAhorroValidator().Validate(
            new BloquearCuentaAhorro(Guid.CreateVersion7(), "Total", new string('x', 101), Usuario));

        Assert.False(r.IsValid);
    }

    [Theory]
    [InlineData(10, true)]
    [InlineData(0, false)]
    [InlineData(-5, false)]
    public void RetenerValidador_ExigeMontoPositivo(int monto, bool valido)
    {
        var r = new RetenerFondosCuentaAhorroValidator().Validate(
            new RetenerFondosCuentaAhorro(Guid.CreateVersion7(), monto, "Garantía", Usuario));

        Assert.Equal(valido, r.IsValid);
    }

    [Fact]
    public void LiberarValidador_ExigeLaRetencionYLaCuenta()
    {
        var r = new LiberarFondosCuentaAhorroValidator().Validate(
            new LiberarFondosCuentaAhorro(Guid.Empty, Guid.Empty, Usuario));

        Assert.False(r.IsValid);
        Assert.Equal(2, r.Errors.Count);
    }
}
