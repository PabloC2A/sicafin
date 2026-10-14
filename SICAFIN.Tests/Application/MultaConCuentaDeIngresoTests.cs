using NSubstitute;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Catalogos.Handlers;
using SICAFIN.Application.Common;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Tests.Application;

/// <summary>
/// Una multa es ingreso de la institución: exige su cuenta de ingreso y esa cuenta es de ingresos, nunca un pasivo
/// (una multa en una cuenta de impuestos por pagar infla el pasivo fiscal y sub-declara el ingreso).
/// </summary>
public sealed class MultaConCuentaDeIngresoTests
{
    private static ICuentaContableRepositorio Plan()
    {
        var plan = Substitute.For<ICuentaContableRepositorio>();
        plan.ObtenerPorCodigoAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call => CuentaContable.Crear((string)call[0]!, "Cuenta", true));
        return plan;
    }

    private static CrearCargoHandler Crear(out IUnitOfWork uow)
    {
        uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
        return new CrearCargoHandler(Substitute.For<ICargoRepositorio>(), Plan(), uow);
    }

    private static CrearCargo Multa(string? cuenta) =>
        new("Multa de inasistencia", 2m, "Cliente", "Manual", "admin", EsMulta: true, CuentaIngresoCodigo: cuenta);

    [Fact]
    public async Task Crear_UnaMultaSinCuenta_SeRechaza()
    {
        var handler = Crear(out var uow);

        var r = await handler.Handle(Multa(null), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Contains("exige su cuenta de ingreso", r.Errores[0].Mensaje);
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("2.5.05.10")] // pasivo: retenciones por pagar
    [InlineData("1.1.01.05.05")] // activo: caja
    public async Task Crear_UnaMultaConCuentaQueNoEsDeIngresos_SeRechaza(string cuenta)
    {
        var handler = Crear(out _);

        var r = await handler.Handle(Multa(cuenta), CancellationToken.None);

        Assert.False(r.EsExitoso);
    }

    [Fact]
    public async Task Crear_UnaMultaConCuentaDeIngresos_SeAcepta()
    {
        var handler = Crear(out _);

        var r = await handler.Handle(Multa("5.4.90.05.10"), CancellationToken.None);

        Assert.True(r.EsExitoso, string.Join(" | ", r.Errores.Select(e => e.Mensaje)));
    }

    [Fact]
    public async Task Crear_UnCargoQueNoEsMulta_SigueAdmitiendoCuentaDePasivoPorCuentaDeTerceros()
    {
        var handler = Crear(out _);

        var r = await handler.Handle(
            new CrearCargo("Seguro de desgravamen", 1m, "Credito", "Manual", "admin", CuentaIngresoCodigo: "2.5.90.90.10"),
            CancellationToken.None);

        Assert.True(r.EsExitoso, string.Join(" | ", r.Errores.Select(e => e.Mensaje)));
    }

    [Fact]
    public async Task Actualizar_UnaMulta_NoAdmiteCuentaDePasivo()
    {
        var multa = Cargo.Crear("Multa", 2m, AplicaCargoA.Cliente, MomentoCargo.Manual, esMulta: true,
            cuentaIngresoCodigo: "5.4.90.05.10");
        var cargos = Substitute.For<ICargoRepositorio>();
        cargos.ObtenerPorIdAsync(multa.Id, Arg.Any<CancellationToken>()).Returns(multa);
        var handler = new ActualizarCargoHandler(cargos, Plan(), Substitute.For<IUnitOfWork>());

        var r = await handler.Handle(
            new ActualizarCargo(multa.Id, 2m, "admin", CuentaIngresoCodigo: "2.5.05.10"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("5.4.90.05.10", multa.CuentaIngresoCodigo);
    }
}
