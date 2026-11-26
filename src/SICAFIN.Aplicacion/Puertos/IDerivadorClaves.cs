namespace SICAFIN.Aplicacion.Puertos;

/// <summary>
/// Puerto de derivación y verificación de contraseñas con Argon2id en formato PHC
/// (implementado por SCRUM-31 en <c>SICAFIN.Infraestructura.Datos</c>, ADR-033).
/// </summary>
public interface IDerivadorClaves
{
    /// <summary>Deriva el resumen criptográfico PHC <c>$argon2id$...</c> de la contraseña.</summary>
    string Derivar(string contrasenia);

    /// <summary>Verifica una contraseña contra su resumen PHC almacenado.</summary>
    bool Verificar(string contrasenia, string hashPhc);
}
