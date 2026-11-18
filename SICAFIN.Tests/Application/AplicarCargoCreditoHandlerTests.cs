using NSubstitute;
using SICAFIN.Application.Common;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Application.Creditos.Handlers;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Tests.Application;

public sealed class AplicarCargoCreditoHandlerTests
{
    private static Credito CreditoActivo()
    {
        var credito = Credito.Solicitar("CRE-01-000010", Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), null, 12m, 6m, 100m, 5000m, 12, false, 1200m, 12, new DateOnly(2026, 1, 5));
        credito.Aprobar("GERENTE1", new DateOnly(2026, 1, 6));
        credito.Desembolsar("CAJERO1", new DateOnly(2026, 1, 6));
        return credito;
    }

    [Fact]
    public async Task CargoInactivoONoAplicaACredito_RechazaYNoGuarda()
    {
        var credito = CreditoActivo();
        var creditos = Substitute.For<ICreditoRepositorio>();
        creditos.ObtenerPorIdAsync(credito.Id, Arg.Any<CancellationToken>()).Returns(credito);

        var inactivo = Cargo.Crear("Seguro inactivo", 10m, AplicaCargoA.Credito, MomentoCargo.Manual);
        inactivo.Desactivar();
        var deAhorro = Cargo.Crear("Solo ahorro", 5m, AplicaCargoA.Ahorro, MomentoCargo.Manual);

        var cargos = Substitute.For<ICargoRepositorio>();
        cargos.ObtenerPorIdAsync(inactivo.Id, Arg.Any<CancellationToken>()).Returns(inactivo);
        cargos.ObtenerPorIdAsync(deAhorro.Id, Arg.Any<CancellationToken>()).Returns(deAhorro);

        var uow = Substitute.For<IUnitOfWork>();
        var handler = new AplicarCargoCreditoHandler(creditos, cargos, uow);

        var rInactivo = await handler.Handle(new AplicarCargoCredito(
            credito.Id, inactivo.Id, inactivo.Nombre, TipoCargoCredito.SeguroDesgravamen, MomentoCargoCredito.Cuota,
            10m, "GERENTE1", CuotaNumero: 1), CancellationToken.None);
        var rAhorro = await handler.Handle(new AplicarCargoCredito(
            credito.Id, deAhorro.Id, deAhorro.Nombre, TipoCargoCredito.GastoCobranza, MomentoCargoCredito.Cuota,
            5m, "GERENTE1", CuotaNumero: 1), CancellationToken.None);

        Assert.False(rInactivo.EsExitoso);
        Assert.Contains("inactivo", rInactivo.Errores[0].Mensaje, StringComparison.OrdinalIgnoreCase);
        Assert.False(rAhorro.EsExitoso);
        Assert.Contains("no aplica para créditos", rAhorro.Errores[0].Mensaje, StringComparison.OrdinalIgnoreCase);
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CargoActivoDeCredito_AplicaYGuarda()
    {
        var credito = CreditoActivo();
        var creditos = Substitute.For<ICreditoRepositorio>();
        creditos.ObtenerPorIdAsync(credito.Id, Arg.Any<CancellationToken>()).Returns(credito);

        var activo = Cargo.Crear("Seguro", 12m, AplicaCargoA.Credito, MomentoCargo.Manual);
        var cargos = Substitute.For<ICargoRepositorio>();
        cargos.ObtenerPorIdAsync(activo.Id, Arg.Any<CancellationToken>()).Returns(activo);

        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
        var handler = new AplicarCargoCreditoHandler(creditos, cargos, uow);

        var res = await handler.Handle(new AplicarCargoCredito(
            credito.Id, activo.Id, "Seguro cuota 1", TipoCargoCredito.SeguroDesgravamen, MomentoCargoCredito.Cuota,
            12m, "GERENTE1", CuotaNumero: 1), CancellationToken.None);

        Assert.True(res.EsExitoso);
        Assert.Equal(0, res.Valor);
        Assert.Single(credito.Cargos);
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }
}
