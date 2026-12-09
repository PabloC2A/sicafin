using System.Security.Cryptography;
using System.Text;
using SICAFIN.Aplicacion.Puertos;

namespace SICAFIN.Pruebas.Comun;

/// <summary>
/// Implementación determinista y veloz de <see cref="IDerivadorClaves"/> para pruebas funcionales
/// no criptográficas (evita ejecutar Argon2id 64 MiB repetidamente en escenarios de negocio).
/// Las pruebas criptográficas dedicadas (<c>DerivadorClavesPruebas</c>, <c>ServicioIniciarSesionPruebas</c>)
/// siguen usando el derivador real Argon2id.
/// </summary>
internal sealed class DerivadorClavesRapidoPrueba : IDerivadorClaves
{
    private const string PrefijoPrueba = "$argon2id$v=19$m=19456,t=1,p=1$cHJ1ZWJh$";

    public string Derivar(string contrasenia)
    {
        ArgumentException.ThrowIfNullOrEmpty(contrasenia);
        var digest = SHA256.HashData(Encoding.UTF8.GetBytes(contrasenia));
        return PrefijoPrueba + Convert.ToBase64String(digest);
    }

    public bool Verificar(string contrasenia, string hashPhc)
    {
        if (string.IsNullOrEmpty(contrasenia) || string.IsNullOrEmpty(hashPhc))
        {
            return false;
        }

        var esperado = Derivar(contrasenia);
        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(esperado),
            Encoding.UTF8.GetBytes(hashPhc));
    }
}
