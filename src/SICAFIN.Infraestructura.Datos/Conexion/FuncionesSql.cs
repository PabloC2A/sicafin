using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.Sqlite;

namespace SICAFIN.Infraestructura.Datos.Conexion;

/// <summary>
/// Funciones escalares que el esquema necesita en cada conexión (SCRUM-80): <c>sha256()</c> para
/// la bitácora encadenada y <c>v_aud_cadena_rota</c>, y <c>ctx_sesion()</c> para que los
/// disparadores sepan qué sesión escribe.
/// </summary>
public static class FuncionesSql
{
    /// <summary>Nombre de la función de huella en SQL.</summary>
    public const string Sha256 = "sha256";

    /// <summary>Nombre de la función de sesión en SQL.</summary>
    public const string CtxSesion = "ctx_sesion";

    /// <summary>Registra las dos funciones en una conexión abierta.</summary>
    /// <param name="conexion">Conexión abierta por <see cref="FabricaConexiones"/>.</param>
    /// <param name="sesionActual">
    /// Devuelve la sesión de la operación en curso (la entrega U-01 desde su contexto de sesión).
    /// Se consulta en cada llamada de SQL: la conexión nunca guarda una sesión propia.
    /// </param>
    public static void Registrar(SqliteConnection conexion, Func<Guid?> sesionActual)
    {
        ArgumentNullException.ThrowIfNull(conexion);
        ArgumentNullException.ThrowIfNull(sesionActual);

        conexion.CreateFunction<string?, string?>(Sha256, HuellaSha256, isDeterministic: true);
        conexion.CreateFunction(CtxSesion, () => sesionActual()?.ToString("D", CultureInfo.InvariantCulture), isDeterministic: false);
    }

    /// <summary>SHA-256 del texto en UTF-8, en hexadecimal en minúsculas; <c>NULL</c> si el texto es <c>NULL</c>.</summary>
    public static string? HuellaSha256(string? texto) =>
        texto is null ? null : Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(texto)));
}
