using NSubstitute;
using SICAFIN.Application.Common;
using SICAFIN.Application.Personal.Comandos;
using SICAFIN.Application.Personal.Handlers;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Personal;

namespace SICAFIN.Tests.Application;

/// <summary>
/// Invariante de cartera: un oficial con clientes vigentes no se desactiva.
/// </summary>
public sealed class PersonalCarteraTests
{
    private static readonly Guid SucursalId = Guid.CreateVersion7();
    private const string UsuarioId = "USER_PRUEBA";

    private static Personal CrearOficial() =>
        Personal.Crear("Ana", "Torres", "1101010104", "0999999999", SucursalId, esOficialCredito: true);

    private static (IPersonalRepositorio Personal, IClienteRepositorio Clientes, IUnitOfWork Uow) Mocks(
        Personal? empleado, bool tieneCartera)
    {
        var personal = Substitute.For<IPersonalRepositorio>();
        personal.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call => empleado is not null && empleado.Id == call.Arg<Guid>() ? empleado : null);

        var clientes = Substitute.For<IClienteRepositorio>();
        clientes.TieneClientesVigentesAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(tieneCartera);

        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);

        return (personal, clientes, uow);
    }

    [Fact]
    public async Task Desactivar_ConCarteraVigente_BusinessRule()
    {
        var oficial = CrearOficial();
        var (personal, clientes, uow) = Mocks(oficial, tieneCartera: true);
        var handler = new DesactivarPersonalHandler(personal, clientes, uow);

        var resultado = await handler.Handle(new DesactivarPersonal(oficial.Id, UsuarioId), CancellationToken.None);

        Assert.False(resultado.EsExitoso);
        Assert.Equal("BUSINESS_RULE", resultado.Errores[0].Codigo);
        Assert.True(oficial.Activo);
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Desactivar_SinCartera_Ok()
    {
        var oficial = CrearOficial();
        var (personal, clientes, uow) = Mocks(oficial, tieneCartera: false);
        var handler = new DesactivarPersonalHandler(personal, clientes, uow);

        var resultado = await handler.Handle(new DesactivarPersonal(oficial.Id, UsuarioId), CancellationToken.None);

        Assert.True(resultado.EsExitoso);
        Assert.False(oficial.Activo);
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }
}
