using NSubstitute;
using SICAFIN.Application.Aportes.Consultas;
using SICAFIN.Application.Aportes.Handlers;
using SICAFIN.Domain.Aportes;

namespace SICAFIN.Tests.Application;

public sealed class ObtenerCuentaAporteHandlerTests
{
    [Fact]
    public async Task BuscaNumeroNormalizado_YDevuelveLaIdentidadExacta()
    {
        var repo = Substitute.For<ICuentaAporteRepositorio>();
        var cuenta = CuentaAporte.Abrir("APO-01-000021", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 25m, new(2025, 8, 31));
        repo.ObtenerPorNumeroAsync(cuenta.NumeroCuenta, Arg.Any<CancellationToken>()).Returns(cuenta);
        var result = await new ObtenerCuentaAporteHandler(repo).Handle(new(" apo-01-000021 "), CancellationToken.None);
        Assert.True(result.EsExitoso); Assert.Equal(cuenta.Id, result.Valor.Id); Assert.Equal(cuenta.ClienteId, result.Valor.ClienteId);
    }
    [Theory]
    [InlineData("")]
    [InlineData("APO-01-999999")]
    public async Task NumeroVacioOInexistente_NoDevuelveOtraCuenta(string numero)
    {
        var result = await new ObtenerCuentaAporteHandler(Substitute.For<ICuentaAporteRepositorio>()).Handle(new(numero), CancellationToken.None);
        Assert.False(result.EsExitoso);
    }
}
