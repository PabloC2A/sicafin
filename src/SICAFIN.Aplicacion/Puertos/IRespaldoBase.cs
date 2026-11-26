using SICAFIN.Dominio.Comun;

namespace SICAFIN.Aplicacion.Puertos;

/// <summary>Metadatos de un respaldo cifrado verificado.</summary>
public sealed record RespaldoVerificado(
    string Ruta,
    string HuellaSha256,
    DateTimeOffset GeneradoEnUtc,
    bool CabeceraCifradaVerificada);

/// <summary>
/// Puerto de respaldo en línea cifrado y restauración (U-01 CA-3, CA-4, ADR-031, SCRUM-87, SCRUM-139).
/// Toda implementación debe copiar mediante <c>SqliteConnection.BackupDatabase</c> hacia un destino
/// cifrado (<c>cipher=sqlcipher&amp;legacy=4</c>) y verificar automáticamente que la cabecera no
/// inicia con <c>"SQLite format 3"</c>.
/// </summary>
public interface IRespaldoBase
{
    /// <summary>
    /// Genera una copia cifrada mediante <c>SqliteConnection.BackupDatabase</c>, valida que no tenga
    /// cabecera en texto plano <c>"SQLite format 3"</c> y devuelve su huella SHA-256.
    /// </summary>
    Task<Resultado<RespaldoVerificado>> GenerarCopia(string destino, CancellationToken ct = default);

    /// <summary>Verifica cabecera cifrada, huella SHA-256 e integridad del respaldo.</summary>
    Task<Resultado<bool>> VerificarCopia(string ruta, string huellaEsperada, CancellationToken ct = default);

    /// <summary>Restaura la base desde un respaldo cifrado previamente verificado.</summary>
    Task<Resultado> Restaurar(string ruta, string huellaEsperada, CancellationToken ct = default);

    /// <summary>Indica si existe un respaldo cifrado reciente dentro del RPO vigente.</summary>
    Task<bool> HayRespaldoVigente(CancellationToken ct = default);
}
