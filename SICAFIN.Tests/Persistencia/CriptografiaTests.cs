using SICAFIN.Infrastructure;
using SICAFIN.Infrastructure.Security;

namespace SICAFIN.Tests.Persistencia;

public sealed class CriptografiaTests
{
    private readonly CifradorClavesPbkdf2 _cifrador = new();

    [Fact]
    public void CrearHash_GeneraHashYSaltNoVaciosYDiferentes()
    {
        var (hash1, salt1) = _cifrador.CrearHash("password123");
        var (hash2, salt2) = _cifrador.CrearHash("password123");

        Assert.False(string.IsNullOrWhiteSpace(hash1));
        Assert.False(string.IsNullOrWhiteSpace(salt1));
        Assert.NotEqual(salt1, salt2); // Cada hash debe tener su propio salt aleatorio
        Assert.NotEqual(hash1, hash2);
    }

    [Fact]
    public void Verificar_ConClaveCorrecta_RetornaTrue()
    {
        const string clave = "Admin.2026!#Segura";
        var (hash, salt) = _cifrador.CrearHash(clave);

        var resultado = _cifrador.Verificar(clave, hash, salt);

        Assert.True(resultado);
    }

    [Fact]
    public void Verificar_ConClaveIncorrecta_RetornaFalse()
    {
        var (hash, salt) = _cifrador.CrearHash("ClaveOriginal");

        var resultado = _cifrador.Verificar("ClaveIncorrecta", hash, salt);

        Assert.False(resultado);
    }

    [Fact]
    public void Verificar_ConBase64Invalido_RetornaFalseSinExcepcion()
    {
        var resultado1 = _cifrador.Verificar("clave", "no-es-base64", "no-es-base64");
        var resultado2 = _cifrador.Verificar("clave", "", "");

        Assert.False(resultado1);
        Assert.False(resultado2);
    }

    [Fact]
    public void RutaBaseDatos_Predeterminada_ConstruyeCadenaConPassword()
    {
        var cadena = RutaBaseDatos.Predeterminada();

        Assert.Contains("Data Source=", cadena);
        Assert.Contains("Password=", cadena);
    }

    [Fact]
    public void RutaBaseDatos_ClaveCifrado_RetornaClaveValidaEnDesarrollo()
    {
        var clave = RutaBaseDatos.ClaveCifrado();

        Assert.True(clave.Length >= 8);
    }
}
