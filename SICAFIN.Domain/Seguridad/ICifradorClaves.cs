namespace SICAFIN.Domain.Seguridad;

/// <summary>
/// Puerto para hash y verificación de claves. La implementación (PBKDF2)
/// vive en Infrastructure; el dominio nunca ve texto plano.
/// </summary>
public interface ICifradorClaves
{
    (string Hash, string Salt) CrearHash(string clavePlana);
    bool Verificar(string clavePlana, string hash, string salt);
}
