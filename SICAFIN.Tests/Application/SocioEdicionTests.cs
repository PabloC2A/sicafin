using NSubstitute;
using SICAFIN.Application.Common;
using SICAFIN.Application.Clientes;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Clientes.Handlers;
using SICAFIN.Application.Clientes.Validadores;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Application;

/// <summary>
/// Edición del socio por la aplicación: lo que muestra el DTO, el documento de otro socio, los validadores y la edición
/// general. Las reglas de la entidad están en <c>ClienteTests</c>; la persistencia, en <c>ClientePersistenciaTests</c>.
/// </summary>
public sealed class SocioEdicionTests
{
    private static Cliente Crear(Direccion? domicilio = null) => Cliente.Crear("CLI-01-000001", "1101010104", TipoDocumento.Cedula,
        "Juan", "Pérez", Guid.NewGuid(), new DateOnly(2026, 10, 5), "operador", domicilio);

    [Fact]
    public void RegistroConDomicilio_ApareceEnDtoYConservaNumero()
    {
        var cliente = Crear(new Direccion("Calle Uno", "12", "Loja", "Loja"));
        var domicilio = Assert.Single(ClienteMapper.ADto(cliente).Direcciones);
        Assert.Equal("Calle Uno", domicilio.Calle);
        Assert.Equal("12", domicilio.Linea1);
    }

    [Fact]
    public async Task DocumentoDeOtroSocio_NoGuardaCambios()
    {
        var cliente = Crear(); var repo = Substitute.For<IClienteRepositorio>(); var uow = Substitute.For<IUnitOfWork>();
        repo.ObtenerPorIdAsync(cliente.Id, Arg.Any<CancellationToken>()).Returns(cliente);
        repo.ObtenerPorDocumentoAsync("1701234567", Arg.Any<CancellationToken>()).Returns(Crear());
        var handler = new ActualizarIdentificadorHandler(repo, uow);
        var r = await handler.Handle(new ActualizarIdentificador(cliente.Id, cliente.Identificadores.Single().Id,
            "Cedula", "1701234567", "operador"), default);
        Assert.False(r.EsExitoso);
        Assert.Equal("1101010104", cliente.NumeroDocumento);
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public void Validadores_RechazanDocumentoInvalidoYDireccionSinCiudad()
    {
        Assert.False(new ActualizarIdentificadorValidator().Validate(new ActualizarIdentificador(Guid.NewGuid(), Guid.NewGuid(), "Cedula", "123", "operador")).IsValid);
        Assert.False(new ActualizarDireccionValidator().Validate(new ActualizarDireccion(Guid.NewGuid(), Guid.NewGuid(), "Domicilio", "", "Loja", "operador")).IsValid);
    }

    [Fact]
    public async Task EdicionGeneral_ConservaNumeroDeCalleNoExpuestoEnFormulario()
    {
        var cliente = Crear(new Direccion("Calle Uno", "12", "Loja", "Loja"));
        var repo = Substitute.For<IClienteRepositorio>(); var uow = Substitute.For<IUnitOfWork>();
        repo.ObtenerPorIdAsync(cliente.Id, Arg.Any<CancellationToken>()).Returns(cliente);
        var handler = new ActualizarClienteHandler(repo, uow);
        var r = await handler.Handle(new ActualizarCliente(cliente.Id, "operador", "Juan", "Pérez", Calle: "Calle Dos", Ciudad: "Loja", Provincia: "Loja"), default);
        Assert.True(r.EsExitoso);
        Assert.Equal("12", cliente.Direccion?.Numero);
        Assert.Equal("12", cliente.Direcciones.Single().Linea1);
    }

}
