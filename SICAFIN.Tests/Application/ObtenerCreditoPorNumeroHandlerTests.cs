using SICAFIN.Application.Common;
using NSubstitute;
using SICAFIN.Application.Creditos.Handlers;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Tests.Application;

public sealed class ObtenerCreditoPorNumeroHandlerTests
{
    [Fact]
    public async Task NormalizaNumero_YConservaCreditoYTitular()
    {
        var repo = Substitute.For<ICreditoRepositorio>();
        var fecha = Substitute.For<IFechaOperativa>();
        fecha.Hoy.Returns(new DateOnly(2026, 11, 14));
        var credito = Credito.Solicitar("CRE-01-000021", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), null,
            14m, 10m, 500m, 5000m, 24, false, 1500m, 12, new(2026, 10, 1));
        repo.ObtenerPorNumeroAsync(credito.NumeroCredito, Arg.Any<CancellationToken>()).Returns(credito);
        var result = await new ObtenerCreditoPorNumeroHandler(repo, fecha).Handle(new(" cre-01-000021 "), CancellationToken.None);
        Assert.True(result.EsExitoso);
        Assert.Equal(credito.Id, result.Valor.Id);
        Assert.Equal(credito.ClienteId, result.Valor.ClienteId);
    }

    [Theory]
    [InlineData("")]
    [InlineData("CRE-01-999999")]
    public async Task NumeroVacioOInexistente_NoDevuelveOtraOperacion(string numero)
    {
        var repo = Substitute.For<ICreditoRepositorio>();
        var result = await new ObtenerCreditoPorNumeroHandler(repo, Substitute.For<IFechaOperativa>())
            .Handle(new(numero), CancellationToken.None);
        Assert.False(result.EsExitoso);
    }
}
