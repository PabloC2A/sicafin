using NSubstitute;
using SICAFIN.Application.Common;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Application.Seguridad.Handlers;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Tests.Application;

public class SeguridadHandlersTests
{
    private static readonly Guid RolId = Guid.CreateVersion7();

    private static Rol RolCajero() =>
        Rol.Crear("Cajero", [Permisos.ClientesConsultar, Permisos.AhorrosOperar], "Ventanilla");

    private static Usuario UsuarioActivo(string hash = "HASH", string salt = "SALT")
    {
        var rol = RolCajero();
        return Usuario.Crear("cajero1", "María López", hash, salt, rol.Id);
    }

    private static (IUsuarioRepositorio Usuarios, IRolRepositorio Roles, ICifradorClaves Cifrador, IUnitOfWork Uow)
        Mocks(Usuario? usuario, Rol? rol, bool claveOk = true)
    {
        var usuarios = Substitute.For<IUsuarioRepositorio>();
        usuarios.ObtenerPorCodigoAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call => usuario is not null && usuario.Codigo == call.Arg<string>() ? usuario : null);
        usuarios.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call => usuario is not null && usuario.Id == call.Arg<Guid>() ? usuario : null);

        var roles = Substitute.For<IRolRepositorio>();
        roles.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(rol);

        var cifrador = Substitute.For<ICifradorClaves>();
        cifrador.CrearHash(Arg.Any<string>()).Returns(("HASH-NUEVO", "SALT-NUEVO"));
        cifrador.Verificar(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>()).Returns(claveOk);

        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);

        return (usuarios, roles, cifrador, uow);
    }

    [Fact]
    public async Task Autenticar_CredencialesValidas_DevuelveSesionConPermisos()
    {
        var usuario = UsuarioActivo();
        var rol = RolCajero();
        var (usuarios, roles, cifrador, uow) = Mocks(usuario, rol);
        var handler = new AutenticarUsuarioHandler(usuarios, roles, cifrador, uow);

        var resultado = await handler.Handle(new AutenticarUsuario("CAJERO1", "clave123"), CancellationToken.None);

        Assert.True(resultado.EsExitoso);
        Assert.Equal("cajero1", resultado.Valor.Codigo);
        Assert.Equal("Cajero", resultado.Valor.Rol);
        Assert.Contains(Permisos.AhorrosOperar, resultado.Valor.Permisos);
        Assert.Equal(0, usuario.IntentosFallidos);
        Assert.NotNull(usuario.UltimoAcceso);
    }

    [Fact]
    public async Task Autenticar_ClaveIncorrecta_SumaIntentoYGuarda()
    {
        var usuario = UsuarioActivo();
        var rol = RolCajero();
        var (usuarios, roles, cifrador, uow) = Mocks(usuario, rol, claveOk: false);
        var handler = new AutenticarUsuarioHandler(usuarios, roles, cifrador, uow);

        var resultado = await handler.Handle(new AutenticarUsuario("cajero1", "mala"), CancellationToken.None);

        Assert.False(resultado.EsExitoso);
        Assert.Equal("INVALID", resultado.Errores[0].Codigo);
        Assert.Equal(1, usuario.IntentosFallidos);
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Autenticar_UsuarioBloqueado_NoVerificaClave()
    {
        var usuario = UsuarioActivo();
        usuario.Bloquear("Prueba");
        var rol = RolCajero();
        var (usuarios, roles, cifrador, uow) = Mocks(usuario, rol);
        var handler = new AutenticarUsuarioHandler(usuarios, roles, cifrador, uow);

        var resultado = await handler.Handle(new AutenticarUsuario("cajero1", "clave123"), CancellationToken.None);

        Assert.False(resultado.EsExitoso);
        cifrador.DidNotReceive().Verificar(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>());
    }

    [Fact]
    public async Task RegistrarUsuario_CodigoDuplicado_Conflict()
    {
        var existente = UsuarioActivo();
        var rol = RolCajero();
        var (usuarios, roles, cifrador, uow) = Mocks(existente, rol);
        var handler = new RegistrarUsuarioHandler(usuarios, roles, cifrador, uow);

        var resultado = await handler.Handle(
            new RegistrarUsuario("cajero1", "Otro", "clave123", rol.Id, "admin"), CancellationToken.None);

        Assert.False(resultado.EsExitoso);
        Assert.Equal("CONFLICT", resultado.Errores[0].Codigo);
    }

    [Fact]
    public async Task CambiarClave_ActualIncorrecta_Invalid()
    {
        var usuario = UsuarioActivo();
        var (usuarios, _, cifrador, uow) = Mocks(usuario, null, claveOk: false);
        var handler = new CambiarClaveHandler(usuarios, cifrador, uow);

        var resultado = await handler.Handle(
            new CambiarClave(usuario.Id, "equivocada", "nueva123"), CancellationToken.None);

        Assert.False(resultado.EsExitoso);
        Assert.Equal("INVALID", resultado.Errores[0].Codigo);
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CrearRol_NombreDuplicado_Conflict()
    {
        var rol = RolCajero();
        var roles = Substitute.For<IRolRepositorio>();
        roles.ObtenerPorNombreAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(rol);
        var uow = Substitute.For<IUnitOfWork>();
        var handler = new CrearRolHandler(roles, uow);

        var resultado = await handler.Handle(
            new CrearRol("Cajero", null, [Permisos.AhorrosOperar], "admin"), CancellationToken.None);

        Assert.False(resultado.EsExitoso);
        Assert.Equal("CONFLICT", resultado.Errores[0].Codigo);
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task BloquearDesbloquear_CicloValido()
    {
        var usuario = UsuarioActivo();
        var (usuarios, _, _, uow) = Mocks(usuario, RolCajero());
        var bloquear = new BloquearUsuarioHandler(usuarios, uow);
        var desbloquear = new DesbloquearUsuarioHandler(usuarios, uow);

        var b = await bloquear.Handle(new BloquearUsuario(usuario.Id, "admin"), CancellationToken.None);
        Assert.True(b.EsExitoso);
        Assert.True(usuario.Bloqueado);

        var d = await desbloquear.Handle(new DesbloquearUsuario(usuario.Id, "admin"), CancellationToken.None);
        Assert.True(d.EsExitoso);
        Assert.False(usuario.Bloqueado);
    }

    [Fact]
    public async Task CambiarClave_OtroUsuarioSinPermisoAdmin_RetornaForbidden()
    {
        var objetivo = Usuario.Crear("admin1", "Administrador", "HASH", "SALT", RolId);
        var (usuarios, _, cifrador, uow) = Mocks(objetivo, RolCajero(), claveOk: true);
        var atacante = new AutorizacionBehaviorTests.UsuarioPrueba("cajero1", Permisos.ClientesConsultar);
        var handler = new CambiarClaveHandler(usuarios, cifrador, uow, atacante);

        var resultado = await handler.Handle(
            new CambiarClave(objetivo.Id, "actual", "NuevaClave123!"),
            CancellationToken.None);

        Assert.False(resultado.EsExitoso);
        Assert.Equal("FORBIDDEN", resultado.Errores[0].Codigo);
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }
}
