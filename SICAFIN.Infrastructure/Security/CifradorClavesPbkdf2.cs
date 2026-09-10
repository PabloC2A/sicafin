using System.Security.Cryptography;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Infrastructure.Security;

/// <summary>
/// PBKDF2-SHA256 con salt aleatorio de 128 bits. Parámetros al nivel de
/// OWASP para almacenamiento de claves.
/// </summary>
internal sealed class CifradorClavesPbkdf2 : ICifradorClaves
{
    private const int Iteraciones = 100_000;
    private const int TamanoSalt = 16;
    private const int TamanoHash = 32;

    public (string Hash, string Salt) CrearHash(string clavePlana)
    {
        var salt = RandomNumberGenerator.GetBytes(TamanoSalt);
        var hash = Rfc2898DeriveBytes.Pbkdf2(clavePlana, salt, Iteraciones, HashAlgorithmName.SHA256, TamanoHash);
        return (Convert.ToBase64String(hash), Convert.ToBase64String(salt));
    }

    public bool Verificar(string clavePlana, string hash, string salt)
    {
        try
        {
            var saltBytes = Convert.FromBase64String(salt);
            var hashEsperado = Convert.FromBase64String(hash);
            var hashActual = Rfc2898DeriveBytes.Pbkdf2(clavePlana, saltBytes, Iteraciones, HashAlgorithmName.SHA256, TamanoHash);
            return CryptographicOperations.FixedTimeEquals(hashActual, hashEsperado);
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
