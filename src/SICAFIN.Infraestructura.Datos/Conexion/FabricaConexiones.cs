using System.Runtime.CompilerServices;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.Sqlite;

[assembly: InternalsVisibleTo("SICAFIN.Pruebas")]

namespace SICAFIN.Infraestructura.Datos.Conexion;

/// <summary>Cómo llega la clave de la base en <see cref="OpcionesConexion.ClaveBase"/>.</summary>
public enum ProteccionClave
{
    /// <summary>Producción: Windows DPAPI, ámbito de la cuenta dedicada del servicio (ADR-031).</summary>
    Dpapi,

    /// <summary>Solo laboratorio controlado: la clave llega en claro por variable de entorno.</summary>
    Ninguna,
}

/// <summary>Opciones de la fábrica (sección <c>Datos</c> de la configuración del servicio).</summary>
public sealed class OpcionesConexion
{
    /// <summary>Ruta del archivo <c>caja.db</c>.</summary>
    public required string RutaBase { get; init; }

    /// <summary>
    /// Clave de cifrado: protegida con DPAPI y en Base64 (<see cref="ProteccionClave.Dpapi"/>) o en
    /// claro solo en laboratorio (<see cref="ProteccionClave.Ninguna"/>). Nunca va en el código ni en
    /// un archivo en claro del repositorio.
    /// </summary>
    public string? ClaveBase { get; init; }

    /// <summary>Protección con que llega <see cref="ClaveBase"/>.</summary>
    public ProteccionClave Proteccion { get; init; } = ProteccionClave.Dpapi;

    /// <summary>Versión del esquema que espera esta versión del software (<c>PRAGMA user_version</c>).</summary>
    public int VersionEsquemaEsperada { get; init; } = FabricaConexiones.VersionEsquemaActual;

    /// <summary>
    /// Solo pruebas (U-00 CA-3, SCRUM-80 CA-4): abre copias sin cifrar. No es público ni se lee de
    /// la configuración del servicio.
    /// </summary>
    internal bool SinCifradoParaPruebas { get; init; }
}

/// <summary>Error de conexión sin datos sensibles: el mensaje nunca contiene la clave.</summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1710:Identifiers should have correct suffix",
    Justification = "Nombres en español (DEC-06): «Error…» en lugar del sufijo inglés «Exception».")]
public sealed class ErrorConexion : Exception
{
    /// <summary>Crea el error.</summary>
    public ErrorConexion()
    {
    }

    /// <summary>Crea el error con un mensaje.</summary>
    public ErrorConexion(string message)
        : base(message)
    {
    }

    /// <summary>Crea el error con un mensaje y la causa (cuyo texto tampoco contiene la clave).</summary>
    public ErrorConexion(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>
/// Única fábrica de conexiones a la base de la caja (SCRUM-80, ADR-031, ADR-035). Cada conexión
/// sale cifrada con SQLite3 Multiple Ciphers en esquema compatible con SQLCipher v4, con los
/// pragmas de <c>00_pragmas.sql</c> aplicados y las funciones <c>sha256()</c> y
/// <c>ctx_sesion()</c> registradas. Sin <c>Pooling</c>: ninguna conexión hereda estado de otra.
/// </summary>
public sealed class FabricaConexiones
{
    /// <summary>Versión del esquema que entrega <c>03_datos/modelo-fisico-sqlite/</c>.</summary>
    public const int VersionEsquemaActual = 2;

    /// <summary>
    /// Pragmas de cada conexión, en el orden de <c>03_datos/modelo-fisico-sqlite/00_pragmas.sql</c>
    /// (una prueba exige que coincidan con ese archivo, que es la fuente única).
    /// </summary>
    internal static readonly string[] Pragmas =
    [
        "PRAGMA foreign_keys = ON;",
        "PRAGMA journal_mode = WAL;",
        "PRAGMA synchronous = FULL;",
        "PRAGMA busy_timeout = 5000;",
        "PRAGMA temp_store = MEMORY;",
        "PRAGMA cache_size = -16000;",
        "PRAGMA recursive_triggers = OFF;",
    ];

    private const string ParametrosCifrado = "cipher=sqlcipher&legacy=4";

    private readonly OpcionesConexion _opciones;
    private readonly Func<Guid?> _sesionActual;
    private ResultadoArranque? _arranque;

    /// <summary>Crea la fábrica.</summary>
    /// <param name="opciones">Ruta, clave y versión de esquema esperada.</param>
    /// <param name="sesionActual">Sesión de la operación en curso para <c>ctx_sesion()</c> (U-01).</param>
    public FabricaConexiones(OpcionesConexion opciones, Func<Guid?> sesionActual)
    {
        ArgumentNullException.ThrowIfNull(opciones);
        ArgumentNullException.ThrowIfNull(sesionActual);
        ArgumentException.ThrowIfNullOrWhiteSpace(opciones.RutaBase);
        _opciones = opciones;
        _sesionActual = sesionActual;
    }

    /// <summary>Opciones con que se creó la fábrica.</summary>
    public OpcionesConexion Opciones => _opciones;

    /// <summary>Resultado de la última verificación de arranque, o <c>null</c> si aún no se verificó.</summary>
    public ResultadoArranque? Arranque => _arranque;

    /// <summary>
    /// Ejecuta la verificación de arranque y guarda su resultado. Hasta que no dé
    /// <see cref="EstadoArranque.Operativo"/>, <see cref="Abrir"/> no entrega conexiones.
    /// </summary>
    public ResultadoArranque VerificarArranque() => _arranque = VerificacionArranque.Verificar(this);

    /// <summary>Abre una conexión para la operación normal.</summary>
    /// <exception cref="ErrorConexion">El arranque no se verificó o no está operativo.</exception>
    public SqliteConnection Abrir()
    {
        if (_arranque?.Estado != EstadoArranque.Operativo)
        {
            throw new ErrorConexion(_arranque?.Estado == EstadoArranque.Restringido
                ? "La base requiere migración: solo se permite administración técnica (respaldo y actualización)."
                : "La verificación de arranque no se ejecutó o falló; la aplicación no opera.");
        }

        return AbrirSinVerificar();
    }

    /// <summary>
    /// Abre una conexión para administración técnica (CU-D16.1 respaldo y CU-D16.2 actualización).
    /// Se permite en modo restringido, nunca si la verificación de arranque falló.
    /// </summary>
    public SqliteConnection AbrirAdministracionTecnica()
    {
        if (_arranque?.Estado is not (EstadoArranque.Operativo or EstadoArranque.Restringido))
        {
            throw new ErrorConexion("La verificación de arranque no se ejecutó o falló; la aplicación no opera.");
        }

        return AbrirSinVerificar();
    }

    /// <summary>
    /// Rota la clave de cifrado (ADR-031): exige un respaldo cifrado verificado previo, aplica
    /// <c>PRAGMA rekey</c>, cierra, reabre con la clave nueva, comprueba que la anterior ya no abre y
    /// que la cabecera sigue sin texto plano. Devuelve las opciones con la clave nueva.
    /// </summary>
    /// <param name="claveNueva">Clave nueva en claro; el llamador la protege con DPAPI al guardarla.</param>
    /// <param name="rutaRespaldoVerificado">Respaldo cifrado de esta misma base, verificado por SCRUM-139.</param>
    public OpcionesConexion RotarClave(string claveNueva, string rutaRespaldoVerificado)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(claveNueva);
        ArgumentException.ThrowIfNullOrWhiteSpace(rutaRespaldoVerificado);
        if (_opciones.SinCifradoParaPruebas)
        {
            throw new ErrorConexion("Una base sin cifrar no tiene clave que rotar.");
        }

        var claveActual = ClaveEnClaro();
        VerificarRespaldo(rutaRespaldoVerificado, claveActual);

        using (var conexion = AbrirSinVerificar())
        using (var comando = conexion.CreateCommand())
        {
            // Mismo esquema de cifrado que la apertura (ADR-031): SQLCipher v4 con legacy=4.
            comando.CommandText = $"PRAGMA cipher = 'sqlcipher'; PRAGMA legacy = 4; PRAGMA rekey = {Literal(claveNueva)};";
            comando.ExecuteNonQuery();
        }

        var nuevas = new OpcionesConexion
        {
            RutaBase = _opciones.RutaBase,
            ClaveBase = claveNueva,
            Proteccion = ProteccionClave.Ninguna,
            VersionEsquemaEsperada = _opciones.VersionEsquemaEsperada,
        };

        using (var conClaveNueva = new FabricaConexiones(nuevas, _sesionActual).AbrirSinVerificar())
        {
            VerificacionArranque.ExigirIntegridad(conClaveNueva);
        }

        if (PuedeAbrirCon(_opciones.RutaBase, claveActual))
        {
            throw new ErrorConexion("La clave anterior sigue abriendo la base después de la rotación.");
        }

        if (VerificacionArranque.CabeceraEsTextoPlano(_opciones.RutaBase))
        {
            throw new ErrorConexion("La base quedó sin cifrar después de la rotación.");
        }

        return nuevas;
    }

    /// <summary>Protege una clave con DPAPI para guardarla en la configuración del servicio.</summary>
    [SupportedOSPlatform("windows")]
    public static string ProtegerClave(string clave)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(clave);
        return Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(clave), null, DataProtectionScope.CurrentUser));
    }

    /// <summary>Abre, aplica la clave, los pragmas y las funciones, sin mirar el estado de arranque.</summary>
    internal SqliteConnection AbrirSinVerificar()
    {
        var conexion = new SqliteConnection(CadenaConexion(_opciones.SinCifradoParaPruebas ? null : ClaveEnClaro()));
        try
        {
            conexion.Open();
            using (var comando = conexion.CreateCommand())
            {
                // La primera lectura obliga a descifrar: una clave errónea falla aquí.
                comando.CommandText = "SELECT count(*) FROM sqlite_schema;";
                comando.ExecuteScalar();
                foreach (var pragma in Pragmas)
                {
                    comando.CommandText = pragma;
                    comando.ExecuteNonQuery();
                }
            }

            FuncionesSql.Registrar(conexion, _sesionActual);
            return conexion;
        }
        catch (SqliteException error)
        {
            conexion.Dispose();
            throw new ErrorConexion(
                error.SqliteErrorCode == 26
                    ? "No se pudo abrir la base: la clave no corresponde o el archivo no es una base de SICAFIN (SQLite Error 26)."
                    : $"No se pudo abrir la base (SQLite Error {error.SqliteErrorCode}).",
                error);
        }
        catch
        {
            conexion.Dispose();
            throw;
        }
    }

    /// <summary>Comprueba si la base abre sin ninguna clave (no debe, salvo en pruebas sin cifrado).</summary>
    internal bool AbreSinClave() => PuedeAbrirCon(_opciones.RutaBase, clave: null);

    private string CadenaConexion(string? clave) => CadenaConexion(_opciones.RutaBase, clave, cifrada: !_opciones.SinCifradoParaPruebas);

    internal static string CadenaConexion(string ruta, string? clave, bool cifrada = true)
    {
        var rutaCompleta = Path.GetFullPath(ruta);
        var origenDatos = cifrada
            ? $"{new Uri(rutaCompleta).AbsoluteUri}?{ParametrosCifrado}"
            : rutaCompleta;

        return new SqliteConnectionStringBuilder
        {
            DataSource = origenDatos,
            Mode = SqliteOpenMode.ReadWrite,
            Password = clave,
            Pooling = false,
        }.ToString();
    }

    private static bool PuedeAbrirCon(string ruta, string? clave)
    {
        try
        {
            using var conexion = new SqliteConnection(CadenaConexion(ruta, clave));
            conexion.Open();
            using var comando = conexion.CreateCommand();
            comando.CommandText = "SELECT count(*) FROM sqlite_schema;";
            comando.ExecuteScalar();
            return true;
        }
        catch (SqliteException)
        {
            return false;
        }
    }

    private static void VerificarRespaldo(string ruta, string clave)
    {
        if (!File.Exists(ruta))
        {
            throw new ErrorConexion("No hay respaldo cifrado verificado previo: no se rota la clave.");
        }

        if (VerificacionArranque.CabeceraEsTextoPlano(ruta))
        {
            throw new ErrorConexion("El respaldo está sin cifrar: no se rota la clave.");
        }

        try
        {
            using var conexion = new SqliteConnection(CadenaConexion(ruta, clave));
            conexion.Open();
            VerificacionArranque.ExigirIntegridad(conexion);
        }
        catch (SqliteException error)
        {
            throw new ErrorConexion("El respaldo no abre con la clave actual o está dañado: no se rota la clave.", error);
        }
    }

    private string ClaveEnClaro()
    {
        if (string.IsNullOrWhiteSpace(_opciones.ClaveBase))
        {
            throw new ErrorConexion("Falta la clave de la base (Datos:ClaveBase): no se abre la base.");
        }

        if (_opciones.Proteccion == ProteccionClave.Ninguna)
        {
            return _opciones.ClaveBase;
        }

        if (!OperatingSystem.IsWindows())
        {
            throw new ErrorConexion("La clave protegida con DPAPI solo se puede usar en Windows.");
        }

        try
        {
            var protegida = Convert.FromBase64String(_opciones.ClaveBase);
            return Encoding.UTF8.GetString(ProtectedData.Unprotect(protegida, null, DataProtectionScope.CurrentUser));
        }
        catch (Exception error) when (error is FormatException or CryptographicException)
        {
            throw new ErrorConexion("La clave protegida no se pudo descifrar con la cuenta del servicio (DPAPI).", error);
        }
    }

    private static string Literal(string texto) => "'" + texto.Replace("'", "''", StringComparison.Ordinal) + "'";
}
