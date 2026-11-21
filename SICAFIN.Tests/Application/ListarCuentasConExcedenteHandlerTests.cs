using NSubstitute;
using SICAFIN.Application.Aportes.Consultas;
using SICAFIN.Application.Aportes.Handlers;

namespace SICAFIN.Tests.Application;

public sealed class ListarCuentasConExcedenteHandlerTests
{
    [Fact]
    public async Task ListarConExcedente_ConservaTitularYSaldoDeLaProyeccion()
    {
        var repo = Substitute.For<ICuentasConExcedenteConsulta>();
        var con = new FilaExcedenteDto(Guid.CreateVersion7(), "APO-01-000021", Guid.CreateVersion7(), 10, 15m, "Titular de prueba");
        repo.ListarAsync(Arg.Any<CancellationToken>()).Returns([con]);

        var handler = new ListarCuentasConExcedenteHandler(repo);
        var r = await handler.Handle(new ListarCuentasConExcedente(), CancellationToken.None);

        Assert.True(r.EsExitoso);
        Assert.Equal(con, Assert.Single(r.Valor));
    }
}
