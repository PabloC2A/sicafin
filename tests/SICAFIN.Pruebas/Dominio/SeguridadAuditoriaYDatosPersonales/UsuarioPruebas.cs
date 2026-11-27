using SICAFIN.Dominio.SeguridadAuditoriaYDatosPersonales;

namespace SICAFIN.Pruebas.Dominio.SeguridadAuditoriaYDatosPersonales;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-31")]
public sealed class UsuarioPruebas
{
    private const string HashEjemplo = "$argon2id$v=19$m=65536,t=3,p=4$AAAAAAAAAAAAAAAAAAAAAA$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA";

    [Fact]
    [Trait("Criterio", "SCRUM-31/CA-1")]
    public void IniciarSesion_UsuarioActivoNaturalYClaveValida_RetornaExito()
    {
        var usuario = CrearUsuario();

        var resultado = usuario.IniciarSesion(claveValida: true);

        Assert.True(resultado.EsExito);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-31/CA-2")]
    public void IniciarSesion_ClaveInvalida_RechazaConESegCredenciales()
    {
        var usuario = CrearUsuario();

        var resultado = usuario.IniciarSesion(claveValida: false);

        Assert.True(resultado.EsFallo);
        Assert.Equal("E-SEG-CREDENCIALES", resultado.Error.Codigo);
    }

    [Theory]
    [InlineData("sistema", true)]
    [InlineData("empresa.coop", false)]
    [Trait("Criterio", "SCRUM-31/CA-7")]
    public void IniciarSesion_CuentaTecnicaOJuridica_RechazaConESegCuentaTecnica(string nombre, bool esNatural)
    {
        var id = nombre == "sistema" ? Usuario.UsuarioSistemaId : Guid.CreateVersion7();
        var usuario = CrearUsuario(usuarioId: id, nombreUsuario: nombre, esPersonaNatural: esNatural);

        var resultado = usuario.IniciarSesion(claveValida: true);

        Assert.True(resultado.EsFallo);
        Assert.Equal("E-SEG-CUENTA-TECNICA", resultado.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-31/CA-2")]
    public void IniciarSesion_UsuarioBloqueado_RechazaConESegUsuarioBloqueado()
    {
        var usuario = CrearUsuario(estado: EstadoUsuario.Bloqueado);

        var resultado = usuario.IniciarSesion(claveValida: true);

        Assert.True(resultado.EsFallo);
        Assert.Equal("E-SEG-USUARIO-BLOQUEADO", resultado.Error.Codigo);
    }

    [Theory]
    [InlineData(EstadoUsuario.Baja, false)]
    [InlineData(EstadoUsuario.Activo, true)]
    [Trait("Criterio", "SCRUM-31/CA-1")]
    public void IniciarSesion_UsuarioDadoDeBaja_RechazaConESegUsuarioInactivo(EstadoUsuario estado, bool conFechaBaja)
    {
        var usuario = CrearUsuario(
            estado: estado,
            fechaBaja: conFechaBaja ? new DateOnly(2026, 11, 20) : null);

        var resultado = usuario.IniciarSesion(claveValida: true);

        Assert.True(resultado.EsFallo);
        Assert.Equal("E-SEG-USUARIO-INACTIVO", resultado.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-31/CA-2")]
    public void Bloquear_TransicionesEstadoES10_CumpleInvariantes()
    {
        var activo = CrearUsuario();
        var ok = activo.Bloquear();
        Assert.True(ok.EsExito);
        Assert.Equal(EstadoUsuario.Bloqueado, activo.Estado);
        Assert.Equal("BLOQUEADO", activo.EstadoComoTexto());

        var repetido = activo.Bloquear();
        Assert.True(repetido.EsFallo);
        Assert.Equal("E-SEG-ESTADO-INVALIDO", repetido.Error.Codigo);

        var sistema = CrearUsuario(usuarioId: Usuario.UsuarioSistemaId, nombreUsuario: "sistema");
        Assert.Equal("E-SEG-CUENTA-TECNICA", sistema.Bloquear().Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-31/CA-4")]
    public void Desbloquear_SoloPermisoAdministrativo_HabilitaUsuarioBloqueado()
    {
        var bloqueado = CrearUsuario(estado: EstadoUsuario.Bloqueado);

        var sinPermiso = bloqueado.Desbloquear(["d1.abrir_turno", "d13.iniciar_sesion"]);
        Assert.True(sinPermiso.EsFallo);
        Assert.Equal("E-SEG-PERMISO-DENEGADO", sinPermiso.Error.Codigo);
        Assert.Equal(EstadoUsuario.Bloqueado, bloqueado.Estado);

        var conPermiso = bloqueado.Desbloquear(["d13.desbloquear_usuario"]);
        Assert.True(conPermiso.EsExito);
        Assert.Equal(EstadoUsuario.Activo, bloqueado.Estado);
    }

    private static Usuario CrearUsuario(
        Guid? usuarioId = null,
        string nombreUsuario = "juan.perez",
        EstadoUsuario estado = EstadoUsuario.Activo,
        DateOnly? fechaBaja = null,
        bool esPersonaNatural = true) =>
        new(
            usuarioId ?? Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            nombreUsuario,
            HashEjemplo,
            segundoFactorActivo: false,
            estado,
            new DateOnly(2026, 1, 10),
            fechaBaja,
            esPersonaNatural);
}
