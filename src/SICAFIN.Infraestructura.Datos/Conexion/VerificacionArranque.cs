using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using Microsoft.Data.Sqlite;

[assembly: InternalsVisibleTo("SICAFIN.Infraestructura.Operacion")]

namespace SICAFIN.Infraestructura.Datos.Conexion;

/// <summary>Resultado de la verificación de arranque.</summary>
public enum EstadoArranque
{
    /// <summary>Todo correcto: la caja opera con normalidad.</summary>
    Operativo,

    /// <summary>
    /// La base tiene una versión de esquema anterior a la que espera el software: solo se permite
    /// administración técnica (respaldo y actualización) hasta migrar (SCRUM-140).
    /// </summary>
    Restringido,

    /// <summary>Alguna verificación falló: la aplicación no opera.</summary>
    Fallido,
}

/// <summary>Estado, versiones y fallas encontradas al arrancar.</summary>
/// <param name="Estado">Estado resultante.</param>
/// <param name="VersionEsquema">Valor de <c>PRAGMA user_version</c>, o <c>null</c> si no se pudo leer.</param>
/// <param name="VersionEsperada">Versión que espera el software.</param>
/// <param name="Fallas">Descripción de cada verificación fallida, sin datos sensibles.</param>
public sealed record ResultadoArranque(EstadoArranque Estado, int? VersionEsquema, int VersionEsperada, IReadOnlyList<string> Fallas);

/// <summary>
/// Verificación de arranque de la base (SCRUM-80 CA-2): cabecera cifrada, que no abra sin clave,
/// pragmas efectivos, funciones registradas, integridad y versión de esquema.
/// </summary>
public static class VerificacionArranque
{
    private static readonly byte[] CabeceraSqlite = Encoding.ASCII.GetBytes("SQLite format 3");

    /// <summary>Huella SHA-256 conocida de «abc», para comprobar que <c>sha256()</c> está registrada.</summary>
    private const string HuellaAbc = "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad";

    /// <summary>Verifica la base de <paramref name="fabrica"/> y devuelve el estado resultante.</summary>
    public static ResultadoArranque Verificar(FabricaConexiones fabrica)
    {
        ArgumentNullException.ThrowIfNull(fabrica);
        try
        {
            using var exclusion = fabrica.AdquirirExclusionCompartida();
            return Verificar(fabrica, exclusion);
        }
        catch (ErrorConexion error)
        {
            return new ResultadoArranque(EstadoArranque.Fallido, null, fabrica.Opciones.VersionEsquemaEsperada, [error.Message]);
        }
    }

    internal static ResultadoArranque Verificar(FabricaConexiones fabrica, ExclusionArchivoBase exclusion)
    {
        ArgumentNullException.ThrowIfNull(fabrica);
        fabrica.ValidarExclusion(exclusion, requiereExclusiva: false);
        var opciones = fabrica.Opciones;
        var fallas = new List<string>();

        if (!File.Exists(opciones.RutaBase))
        {
            return new ResultadoArranque(EstadoArranque.Fallido, null, opciones.VersionEsquemaEsperada, ["No existe el archivo de la base."]);
        }

        if (!opciones.SinCifradoParaPruebas)
        {
            if (CabeceraEsTextoPlano(opciones.RutaBase))
            {
                fallas.Add("La base no está cifrada: su encabezado es «SQLite format 3».");
            }
            else if (fabrica.AbreSinClave())
            {
                fallas.Add("La base abre sin clave.");
            }
        }

        int? version = null;
        try
        {
            using var conexion = fabrica.AbrirDuranteExclusion(exclusion);
            ComprobarPragma(conexion, "foreign_keys", 1L, fallas);
            ComprobarPragma(conexion, "journal_mode", "wal", fallas);
            ComprobarPragma(conexion, "synchronous", 2L, fallas);

            if (!string.Equals(Escalar(conexion, "SELECT sha256('abc');") as string, HuellaAbc, StringComparison.Ordinal))
            {
                fallas.Add("La función sha256() no está registrada o no calcula la huella esperada.");
            }

            try
            {
                Escalar(conexion, "SELECT ctx_sesion();");
            }
            catch (SqliteException)
            {
                fallas.Add("La función ctx_sesion() no está registrada.");
            }

            if (!EsIntegridadOk(conexion))
            {
                fallas.Add("PRAGMA integrity_check no devolvió «ok»: la base está dañada.");
            }

            version = ObtenerVersionEsquema(conexion);
            if (version > opciones.VersionEsquemaEsperada)
            {
                fallas.Add($"La base tiene la versión de esquema {version}, posterior a la {opciones.VersionEsquemaEsperada} que espera este software.");
            }
        }
        catch (ErrorConexion error)
        {
            fallas.Add(error.Message);
        }
        catch (SqliteException error)
        {
            fallas.Add($"Error de SQLite {error.SqliteErrorCode} al verificar la base.");
        }

        var estado = fallas.Count > 0 ? EstadoArranque.Fallido
            : version < opciones.VersionEsquemaEsperada ? EstadoArranque.Restringido
            : EstadoArranque.Operativo;
        return new ResultadoArranque(estado, version, opciones.VersionEsquemaEsperada, fallas);
    }

    /// <summary>Indica si el archivo empieza con el encabezado de una base SQLite sin cifrar.</summary>
    public static bool CabeceraEsTextoPlano(string ruta)
    {
        Span<byte> inicio = stackalloc byte[16];
        using var flujo = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        var leidos = flujo.ReadAtLeast(inicio, inicio.Length, throwOnEndOfStream: false);
        return leidos >= CabeceraSqlite.Length && inicio[..CabeceraSqlite.Length].SequenceEqual(CabeceraSqlite);
    }

    /// <summary>Indica si <c>PRAGMA integrity_check</c> devuelve «ok» en <paramref name="conexion"/>.</summary>
    internal static bool EsIntegridadOk(SqliteConnection conexion)
    {
        ArgumentNullException.ThrowIfNull(conexion);
        return string.Equals(Escalar(conexion, "PRAGMA integrity_check;") as string, "ok", StringComparison.Ordinal);
    }

    /// <summary>Lanza <see cref="ErrorConexion"/> si <c>PRAGMA integrity_check</c> no devuelve «ok».</summary>
    internal static void ExigirIntegridad(SqliteConnection conexion)
    {
        if (!EsIntegridadOk(conexion))
        {
            throw new ErrorConexion("PRAGMA integrity_check no devolvió «ok».");
        }
    }

    /// <summary>Obtiene el valor actual de <c>PRAGMA user_version</c> en <paramref name="conexion"/>.</summary>
    internal static int ObtenerVersionEsquema(SqliteConnection conexion)
    {
        ArgumentNullException.ThrowIfNull(conexion);
        return Convert.ToInt32(Escalar(conexion, "PRAGMA user_version;"), CultureInfo.InvariantCulture);
    }

    private static void ComprobarPragma(SqliteConnection conexion, string pragma, object esperado, List<string> fallas)
    {
        var valor = Escalar(conexion, $"PRAGMA {pragma};");
        if (!Equals(valor, esperado))
        {
            fallas.Add($"PRAGMA {pragma} vale «{valor}» y debe valer «{esperado}».");
        }
    }

    private static object? Escalar(SqliteConnection conexion, string sql)
    {
        using var comando = conexion.CreateCommand();
        comando.CommandText = sql;
        return comando.ExecuteScalar();
    }
}
