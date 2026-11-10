using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;
using SICAFIN.Domain.Seguridad.Eventos;

namespace SICAFIN.Tests.Domain;

public class UsuarioTests
{
    private static readonly Guid RolId = Guid.CreateVersion7();

    private static Usuario CrearUsuario(string codigo = "cajero1") =>
        Usuario.Crear(codigo, "María López", "HASH", "SALT", RolId);

    [Fact]
    public void Crear_NormalizaCodigoAMinusculas()
    {
        var usuario = CrearUsuario("Cajero1");

        Assert.Equal("cajero1", usuario.Codigo);
        Assert.True(usuario.Activo);
        Assert.False(usuario.Bloqueado);
        Assert.Single(usuario.Eventos);
        Assert.IsType<UsuarioRegistrado>(usuario.Eventos[0]);
    }

    [Fact]
    public void Crear_LanzaExcepcionConCodigoCorto()
    {
        Assert.Contains("El código debe tener entre", Assert.Throws<DomainException>(() => CrearUsuario("ab")).Message);
    }

    [Fact]
    public void RegistrarFalloAcceso_BloqueaAlQuintoIntento()
    {
        var usuario = CrearUsuario();

        for (var i = 0; i < 4; i++)
        {
            usuario.RegistrarFalloAcceso();
            Assert.False(usuario.Bloqueado);
        }

        usuario.RegistrarFalloAcceso();

        Assert.True(usuario.Bloqueado);
        Assert.False(usuario.PuedeAcceder);
        Assert.Equal(5, usuario.IntentosFallidos);
        Assert.Contains(usuario.Eventos, e => e is UsuarioBloqueado);
    }

    [Fact]
    public void RegistrarAccesoExitoso_ReseteaIntentos()
    {
        var usuario = CrearUsuario();
        usuario.RegistrarFalloAcceso();
        usuario.RegistrarFalloAcceso();

        usuario.RegistrarAccesoExitoso();

        Assert.Equal(0, usuario.IntentosFallidos);
        Assert.NotNull(usuario.UltimoAcceso);
    }

    [Fact]
    public void Desbloquear_LimpiaBloqueoEIntentos()
    {
        var usuario = CrearUsuario();
        usuario.Bloquear("Prueba");

        usuario.Desbloquear();

        Assert.False(usuario.Bloqueado);
        Assert.Equal(0, usuario.IntentosFallidos);
        Assert.True(usuario.PuedeAcceder);
    }

    [Fact]
    public void CambiarClave_ActualizaHashYSalt()
    {
        var usuario = CrearUsuario();

        usuario.CambiarClave("NUEVOHASH", "NUEVOSALT");

        Assert.Equal("NUEVOHASH", usuario.HashClave);
        Assert.Equal("NUEVOSALT", usuario.Salt);
        Assert.Contains(usuario.Eventos, e => e is ClaveCambiada);
    }

    [Fact]
    public void AsignarRol_RolVacioLanzaExcepcion()
    {
        var usuario = CrearUsuario();

        Assert.Contains("El rol es obligatorio", Assert.Throws<DomainException>(() => usuario.AsignarRol(Guid.Empty)).Message);
    }

    [Fact]
    public void CambiarClave_NoDesbloquea_ElBloqueoManualSoloLoQuitaUnAdministrador()
    {
        var usuario = CrearUsuario();
        usuario.Bloquear("Prueba");

        usuario.CambiarClave("HASH2", "SALT2");

        Assert.Equal("HASH2", usuario.HashClave);
        Assert.True(usuario.Bloqueado);
        Assert.Contains(usuario.Eventos, e => e is SICAFIN.Domain.Seguridad.Eventos.ClaveCambiada);
    }
}
