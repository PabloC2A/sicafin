using NSubstitute;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Handlers;
using SICAFIN.Domain.Clientes;
namespace SICAFIN.Tests.Application;
public sealed class VerificarDocumentoDisponibleHandlerTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DetectaDocumentoPrincipalOIdentificadorAdicional(bool principal)
    {
        var repo = Substitute.For<IClienteRepositorio>();
        var cliente = Cliente.Crear("CLI-01-000001", "1101010104", TipoDocumento.Cedula, "Juan", "Pérez", Guid.NewGuid(), new DateOnly(2026, 10, 5), "operador");
        if (principal) repo.ObtenerPorDocumentoAsync("AB123456", Arg.Any<CancellationToken>()).Returns(cliente);
        else repo.ObtenerPorIdentificadorAsync(TipoDocumento.Pasaporte, "AB123456", Arg.Any<CancellationToken>()).Returns(cliente);
        var r = await new VerificarDocumentoDisponibleHandler(repo).Handle(new("Pasaporte", " AB123456 "), default);
        Assert.True(r.EsExitoso); Assert.False(r.Valor);
    }
    [Fact]
    public async Task DocumentoLibre_DevuelveDisponible()
    {
        var r = await new VerificarDocumentoDisponibleHandler(Substitute.For<IClienteRepositorio>()).Handle(new("Cedula", "1101010104"), default);
        Assert.True(r.EsExitoso); Assert.True(r.Valor);
    }
}
