using NSubstitute;
using SICAFIN.Application.Common;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Application.Creditos.Handlers;
using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Tests.Application;

public sealed class GenerarDevengoMensualHandlerTests
{
    private static Credito CreditoActivo()
    {
        var c = Credito.Solicitar("CRE-01-000031", Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), null, 12m, 6m, 100m, 5000m, 12, requiereGarante: false,
            1200m, 12, new DateOnly(2026, 1, 5));
        c.Aprobar("GERENTE1", new DateOnly(2026, 1, 6));
        c.Desembolsar("CAJERO1", new DateOnly(2026, 1, 6));
        return c;
    }

    [Fact]
    public async Task GeneraDevengoSoloConProductoDeDevengo_EsIdempotentePorMes()
    {
        var credito = CreditoActivo();
        var primera = credito.Cuotas[0];
        var (anio, mes) = (primera.Vencimiento.Year, primera.Vencimiento.Month);

        var creditos = Substitute.For<ICreditoRepositorio>();
        creditos.ListarActivosAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Credito> { credito });

        var producto = ProductoCredito.Crear("Devengo", 12m, 100m, 5000m, 12, devengaInteres: true);
        var productos = Substitute.For<IProductoCreditoRepositorio>();
        productos.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(producto);

        var devengos = Substitute.For<IDevengoInteresRepositorio>();
        devengos.ObtenerAsync(Arg.Any<Guid>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns((DevengoInteresMensual?)null);

        var uow = Substitute.For<IUnitOfWork>();
        var handler = new GenerarDevengoMensualHandler(creditos, productos, devengos, uow);

        var esperado = credito.CalcularDevengoMes(anio, mes);
        Assert.True(esperado > 0);

        var resultado = await handler.Handle(new GenerarDevengoMensual(anio, mes, "CONTADOR1"), CancellationToken.None);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(1, resultado.Valor);
        await devengos.Received(1).AgregarAsync(
            Arg.Is<DevengoInteresMensual>(d =>
                d.CreditoId == credito.Id && d.Anio == anio && d.Mes == mes && d.Monto == esperado && d.CreadoPor == "CONTADOR1"),
            Arg.Any<CancellationToken>());

        // Segunda corrida del mismo mes: idempotente, no duplica.
        devengos.ObtenerAsync(Arg.Any<Guid>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(DevengoInteresMensual.Crear(credito.Id, anio, mes, 10m));
        var segunda = await handler.Handle(new GenerarDevengoMensual(anio, mes, "CONTADOR1"), CancellationToken.None);

        Assert.True(segunda.EsExitoso);
        Assert.Equal(0, segunda.Valor);
        await uow.Received(2).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task OmiteCreditosConProductoSinDevengo()
    {
        var credito = CreditoActivo();
        var creditos = Substitute.For<ICreditoRepositorio>();
        creditos.ListarActivosAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Credito> { credito });

        var producto = ProductoCredito.Crear("Normal", 12m, 100m, 5000m, 12);
        var productos = Substitute.For<IProductoCreditoRepositorio>();
        productos.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(producto);

        var devengos = Substitute.For<IDevengoInteresRepositorio>();
        var uow = Substitute.For<IUnitOfWork>();
        var handler = new GenerarDevengoMensualHandler(creditos, productos, devengos, uow);

        var resultado = await handler.Handle(new GenerarDevengoMensual(2026, 2, "CONTADOR1"), CancellationToken.None);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(0, resultado.Valor);
        await devengos.DidNotReceive().AgregarAsync(
            Arg.Any<DevengoInteresMensual>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task LoteMixto_SoloDevengaCreditosConVencimientoEnElMesYProductoHabilitado()
    {
        var cConDevengo = CreditoActivo();
        var (anio, mes) = (cConDevengo.Cuotas[0].Vencimiento.Year, cConDevengo.Cuotas[0].Vencimiento.Month);
        var montoEsperado = cConDevengo.CalcularDevengoMes(anio, mes);

        var cSinDevengo = Credito.Solicitar("CRE-01-000032", Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), null, 12m, 6m, 100m, 5000m, 12, false, 1200m, 12, new DateOnly(2026, 1, 5));
        cSinDevengo.Aprobar("GERENTE1", new DateOnly(2026, 1, 6));
        cSinDevengo.Desembolsar("CAJERO1", new DateOnly(2026, 1, 6));

        var cMesDistinto = Credito.Solicitar("CRE-01-000033", Guid.CreateVersion7(), cConDevengo.ProductoCreditoId,
            Guid.CreateVersion7(), null, 12m, 6m, 100m, 5000m, 12, false, 1200m, 12, new DateOnly(2026, 3, 5));
        cMesDistinto.Aprobar("GERENTE1", new DateOnly(2026, 3, 6));
        cMesDistinto.Desembolsar("CAJERO1", new DateOnly(2026, 3, 6));

        var creditos = Substitute.For<ICreditoRepositorio>();
        creditos.ListarActivosAsync(Arg.Any<CancellationToken>())
            .Returns([cConDevengo, cSinDevengo, cMesDistinto]);

        var prodDevengo = ProductoCredito.Crear("Devengo", 12m, 100m, 5000m, 12, devengaInteres: true);
        var prodNormal = ProductoCredito.Crear("Normal", 12m, 100m, 5000m, 12, devengaInteres: false);
        var productos = Substitute.For<IProductoCreditoRepositorio>();
        productos.ObtenerPorIdAsync(cConDevengo.ProductoCreditoId, Arg.Any<CancellationToken>()).Returns(prodDevengo);
        productos.ObtenerPorIdAsync(cSinDevengo.ProductoCreditoId, Arg.Any<CancellationToken>()).Returns(prodNormal);

        var devengos = Substitute.For<IDevengoInteresRepositorio>();
        var uow = Substitute.For<IUnitOfWork>();
        var handler = new GenerarDevengoMensualHandler(creditos, productos, devengos, uow);

        var resultado = await handler.Handle(new GenerarDevengoMensual(anio, mes, "CONTADOR1"), CancellationToken.None);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(1, resultado.Valor);
        await devengos.Received(1).AgregarAsync(
            Arg.Is<DevengoInteresMensual>(d => d.CreditoId == cConDevengo.Id && d.Monto == montoEsperado),
            Arg.Any<CancellationToken>());
    }
}
