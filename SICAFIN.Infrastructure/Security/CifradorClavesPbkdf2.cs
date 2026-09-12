using System.Security.Cryptography;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Infrastructure.Security;

/// <summary>
/// PBKDF2-SHA256 con salt aleatorio de 128 bits y zero-allocation mediante Spans.
/// Parámetros al nivel de OWASP para almacenamiento seguro de claves.
/// </summary>
internal sealed class CifradorClavesPbkdf2 : ICifradorClaves
{
    private const int Iteraciones = 100_000;
    private const int TamanoSalt = 16;
    private const int TamanoHash = 32;

    public (string Hash, string Salt) CrearHash(string clavePlana)
    {
        Span<byte> salt = stackalloc byte[TamanoSalt];
        RandomNumberGenerator.Fill(salt);

        Span<byte> hash = stackalloc byte[TamanoHash];
        Rfc2898DeriveBytes.Pbkdf2(clavePlana, salt, hash, Iteraciones, HashAlgorithmName.SHA256);

        return (Convert.ToBase64String(hash), Convert.ToBase64String(salt));
    }

    public bool Verificar(string clavePlana, string hash, string salt)
    {
        try
        {
            Span<byte> saltBytes = stackalloc byte[TamanoSalt];
            if (!Convert.TryFromBase64String(salt, saltBytes, out var bytesSalt) || bytesSalt != TamanoSalt)
                return false;

            Span<byte> hashEsperado = stackalloc byte[TamanoHash];
            if (!Convert.TryFromBase64String(hash, hashEsperado, out var bytesHash) || bytesHash != TamanoHash)
                return false;

            Span<byte> hashActual = stackalloc byte[TamanoHash];
            Rfc2898DeriveBytes.Pbkdf2(clavePlana, saltBytes, hashActual, Iteraciones, HashAlgorithmName.SHA256);

            return CryptographicOperations.FixedTimeEquals(hashActual, hashEsperado);
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
