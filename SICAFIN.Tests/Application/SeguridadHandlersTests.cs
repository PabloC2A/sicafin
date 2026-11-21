using NSubstitute;
using SICAFIN.Application.Common;
using SICAFIN.Application.Seguridad;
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
    public async Task Autenticar_ConflictoDeIntentos_ReleeYCuentaElFalloSobreLaVersionActual()
    {
        var anterior = UsuarioActivo();
        var actual = UsuarioActivo();
        for (var i = 0; i < Usuario.MaxIntentosFallidos - 1; i++) actual.RegistrarFalloAcceso();
        var (usuarios, roles, cifrador, uow) = Mocks(anterior, RolCajero(), claveOk: false);
        usuarios.ObtenerPorCodigoAsync(anterior.Codigo, Arg.Any<CancellationToken>())
            .Returns(anterior, actual);
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromException<int>(new ConflictoConcurrenciaUsuarioException(new InvalidOperationException())),
                Task.FromResult(1));
        var handler = new AutenticarUsuarioHandler(usuarios, roles, cifrador, uow);

        var resultado = await handler.Handle(new AutenticarUsuario(anterior.Codigo, "incorrecta"), CancellationToken.None);

        Assert.False(resultado.EsExitoso);
        Assert.Equal(Usuario.MaxIntentosFallidos, actual.IntentosFallidos);
        Assert.True(actual.Bloqueado);
        uow.Received(1).DescartarCambios();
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
        var handler = new RegistrarUsuarioHandler(usuarios, roles, cifrador, uow,
            new AutorizacionBehaviorTests.UsuarioPrueba("admin", Permisos.Todos().ToArray()));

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
        var handler = new CambiarClaveHandler(usuarios, cifrador, uow, new AutorizacionBehaviorTests.UsuarioPrueba(usuario.Codigo));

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
        var handler = new CrearRolHandler(roles, uow,
            new AutorizacionBehaviorTests.UsuarioPrueba("admin", Permisos.AdminRoles, Permisos.AhorrosOperar));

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
        var (usuarios, roles, _, uow) = Mocks(usuario, RolCajero());
        var actor = new AutorizacionBehaviorTests.UsuarioPrueba("admin", Permisos.Todos().ToArray());
        var bloquear = new BloquearUsuarioHandler(usuarios, uow, roles, actor);
        var desbloquear = new DesbloquearUsuarioHandler(usuarios, uow, roles, actor);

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

    [Fact]
    public async Task BloquearUsuario_PropioUsuario_RechazaConReglaDeNegocio()
    {
        var usuario = UsuarioActivo();
        var (usuarios, roles, _, uow) = Mocks(usuario, RolCajero());
        var handler = new BloquearUsuarioHandler(usuarios, uow, roles,
            new AutorizacionBehaviorTests.UsuarioPrueba(usuario.Codigo, Permisos.AdminUsuarios));

        var r = await handler.Handle(new BloquearUsuario(usuario.Id, usuario.Codigo, "Auto"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("BUSINESS_RULE", r.Errores[0].Codigo);
        Assert.False(usuario.Bloqueado);
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CambiarClave_SinSesionYConAdminYSelf_RespetaPoliticas()
    {
        var objetivo = UsuarioActivo();
        var (usuarios, _, cifrador, uow) = Mocks(objetivo, RolCajero(), claveOk: true);
        cifrador.CrearHash("NuevaClave123!").Returns(("H2", "S2"));

        var sinSesion = new CambiarClaveHandler(usuarios, cifrador, uow, new SICAFIN.Application.Common.Autorizacion.UsuarioNoAutenticado());
        var rNoAuth = await sinSesion.Handle(new CambiarClave(objetivo.Id, "clave123", "NuevaClave123!"), CancellationToken.None);
        Assert.False(rNoAuth.EsExitoso);
        Assert.Equal("FORBIDDEN", rNoAuth.Errores[0].Codigo);

        var admin = new AutorizacionBehaviorTests.UsuarioPrueba("admin", Permisos.AdminUsuarios);
        var conAdmin = new CambiarClaveHandler(usuarios, cifrador, uow, admin);
        var rAdmin = await conAdmin.Handle(new CambiarClave(objetivo.Id, "clave123", "NuevaClave123!"), CancellationToken.None);
        Assert.True(rAdmin.EsExitoso);
        Assert.Equal("admin", objetivo.ModificadoPor);

        cifrador.CrearHash("NuevaClave456!").Returns(("H3", "S3"));
        var self = new CambiarClaveHandler(usuarios, cifrador, uow, new AutorizacionBehaviorTests.UsuarioPrueba(objetivo.Codigo));
        var rSelf = await self.Handle(new CambiarClave(objetivo.Id, "clave123", "NuevaClave456!"), CancellationToken.None);
        Assert.True(rSelf.EsExitoso);
        Assert.Equal("H3", objetivo.HashClave);
    }
}
