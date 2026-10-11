using NSubstitute;
using SICAFIN.Application.Common;
using SICAFIN.Application.Clientes;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Clientes.Handlers;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;
namespace SICAFIN.Tests.Application;
public sealed class FamiliarEdicionTests
{
    [Fact]
    public async Task EditarConservaIdentidadYGuardaCambiosConAuditoria()
    {
        var cliente = Cliente.Crear("CLI-01-000001", "1101010104", TipoDocumento.Cedula, "Juan", "Pérez", Guid.NewGuid(), new DateOnly(2026,10,5), "operador");
        var familiar = cliente.AgregarFamiliar("Ana", Parentesco.Madre, observacion:"Conservar");
        var repo = Substitute.For<IClienteRepositorio>(); var uow = Substitute.For<IUnitOfWork>();
        repo.ObtenerPorIdAsync(cliente.Id, Arg.Any<CancellationToken>()).Returns(cliente);
        var r = await new ActualizarFamiliarHandler(repo,uow).Handle(new ActualizarFamiliar(cliente.Id,familiar.Id,"María","Madre","operador",Telefono:"0999999999"),CancellationToken.None);
        Assert.True(r.EsExitoso); Assert.Equal(familiar.Id, r.Valor);
        Assert.Single(cliente.Familiares); Assert.Equal("María",familiar.Nombres); Assert.Equal("Conservar",familiar.Observacion);
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }
    [Fact]
    public void EditarRechazaFamiliarAjenoYDatosInvalidosSinMutar()
    {
        var cliente = Cliente.Crear("CLI-01-000001", "1101010104", TipoDocumento.Cedula, "Juan", "Pérez", Guid.NewGuid(), new DateOnly(2026,10,5), "operador");
        var familiar = cliente.AgregarFamiliar("Ana", Parentesco.Madre);
        Assert.Contains("El familiar/referencia no pertenece a este cliente", Assert.Throws<DomainException>(()=>cliente.ActualizarFamiliar(Guid.NewGuid(),"Otro",Parentesco.Madre,null,null,null,null,false,null)).Message);
        Assert.Contains("Los nombres del familiar/referencia son obligatorios", Assert.Throws<DomainException>(()=>cliente.ActualizarFamiliar(familiar.Id,"",Parentesco.Madre,null,null,null,null,false,null)).Message);
        Assert.Equal("Ana", familiar.Nombres);
    }
}
