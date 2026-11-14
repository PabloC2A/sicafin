using NSubstitute;
using SICAFIN.Application.Common;
using SICAFIN.Application.Personal.Comandos;
using SICAFIN.Domain.Personal;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Tests.Application;

public sealed class VincularUsuarioPersonalTests
{
    [Fact]
    public async Task VinculoPersisteUnaVez_YRepetirNoDuplicaNiReasigna()
    {
        var p = Personal.Crear("Mariana", "Ponce", "1101010104", "0995550003", Guid.NewGuid(), false);
        var u = Usuario.Crear("mariana.ponce", "Mariana Ponce", "hash", "salt", Guid.NewGuid());
        var repository = Substitute.For<IPersonalRepositorio>(); var users = Substitute.For<IUsuarioRepositorio>(); var work = Substitute.For<IUnitOfWork>();
        repository.ObtenerPorIdAsync(p.Id, Arg.Any<CancellationToken>()).Returns(p);
        repository.ListarAsync(ct: Arg.Any<CancellationToken>()).Returns([p]);
        users.ObtenerPorIdAsync(u.Id, Arg.Any<CancellationToken>()).Returns(u);
        var handler = new VincularUsuarioPersonalHandler(repository, users, work);
        var request = new VincularUsuarioPersonal(p.Id, u.Id, "valeria.rios");
        Assert.True((await handler.Handle(request, default)).EsExitoso);
        Assert.Equal(u.Id, p.UsuarioId);
        Assert.True((await handler.Handle(request, default)).EsExitoso);
        await work.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("personal-inactivo")]
    [InlineData("usuario-inactivo")]
    [InlineData("usuario-de-otro")]
    [InlineData("personal-ya-vinculado")]
    public async Task VinculoIncompatibleNoCambiaAlEmpleadoNiGuarda(string caso)
    {
        var p = Personal.Crear("Mariana", "Ponce", "1101010104", "0995550003", Guid.NewGuid(), false);
        var other = Personal.Crear("Andrés", "Jaramillo", "1710034065", "0995550004", p.SucursalId, false);
        var u = Usuario.Crear("mariana.ponce", "Mariana Ponce", "hash", "salt", Guid.NewGuid());
        if (caso == "personal-inactivo") p.Desactivar();
        if (caso == "usuario-inactivo") u.Desactivar();
        if (caso == "usuario-de-otro") other.EnlazarUsuario(u.Id);
        if (caso == "personal-ya-vinculado") p.EnlazarUsuario(Guid.NewGuid());
        var previous = p.UsuarioId;
        var repository = Substitute.For<IPersonalRepositorio>(); var users = Substitute.For<IUsuarioRepositorio>(); var work = Substitute.For<IUnitOfWork>();
        repository.ObtenerPorIdAsync(p.Id, Arg.Any<CancellationToken>()).Returns(p);
        repository.ListarAsync(ct: Arg.Any<CancellationToken>()).Returns([p, other]);
        users.ObtenerPorIdAsync(u.Id, Arg.Any<CancellationToken>()).Returns(u);
        var handler = new VincularUsuarioPersonalHandler(repository, users, work);
        Assert.False((await handler.Handle(new(p.Id, u.Id, "valeria.rios"), default)).EsExitoso);
        Assert.Equal(previous, p.UsuarioId); repository.DidNotReceive().Actualizar(Arg.Any<Personal>());
        await work.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }
}
