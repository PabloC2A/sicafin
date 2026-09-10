using NSubstitute;
using SICAFIN.Application.Aportes.Consultas;
using SICAFIN.Application.Aportes.Handlers;
using SICAFIN.Application.Common;
using SICAFIN.Domain.Aportes;

namespace SICAFIN.Tests.Application;

public sealed class Fase7AportesTests
{
    private static CuentaAporte CuentaConExcedente()
    {
        var c = CuentaAporte.Abrir("APO-01-000021", Guid.CreateVersion7(),
            Guid.CreateVersion7(), Guid.CreateVersion7(), 10m, new DateOnly(2026, 1, 1));
        c.Comprar(10, "CAJERO1");
        c.AcreditarDividendo(15m, "GERENTE1", 2025);
        return c;
    }

    [Fact]
    public async Task ListarConExcedente_SoloConSaldo()
    {
        var repo = Substitute.For<ICuentaAporteRepositorio>();
        var con = CuentaConExcedente();
        var sin = CuentaAporte.Abrir("APO-01-000022", Guid.CreateVersion7(),
            Guid.CreateVersion7(), Guid.CreateVersion7(), 10m, new DateOnly(2026, 1, 1));
        sin.Comprar(5, "CAJERO1");
        repo.ListarActivasAsync(Arg.Any<CancellationToken>()).Returns([con, sin]);

        var handler = new ListarCuentasConExcedenteHandler(repo);
        var r = await handler.Handle(new ListarCuentasConExcedente(), CancellationToken.None);

        Assert.True(r.EsExitoso);
        var fila = Assert.Single(r.Valor);
        Assert.Equal("APO-01-000021", fila.NumeroCuenta);
        Assert.Equal(15m, fila.ExcedentePorPagar);
    }
}
