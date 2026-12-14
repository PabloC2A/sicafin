using System.Runtime.CompilerServices;
using System.Runtime.Versioning;
using System.Security;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;

[assembly: InternalsVisibleTo("SICAFIN.Pruebas")]

namespace SICAFIN.Infraestructura.Datos.Conexion;

/// <summary>Cómo llega la clave de la base en <see cref="OpcionesConexion.ClaveBase"/>.</summary>
public enum ProteccionClave
{
    /// <summary>Producción: Windows DPAPI, ámbito de la cuenta dedicada del servicio.</summary>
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
    /// Solo pruebas: abre copias sin cifrar. No es público ni se lee de
    /// la configuración del servicio.
    /// </summary>
    internal bool SinCifradoParaPruebas { get; init; }

    /// <summary>Inyección interna para probar estados detenidos entre la publicación y persistencia.</summary>
    internal Action<PuntoRotacionDurable>? InyectarFallaRotacionDurable { get; init; }
}

/// <summary>Error de conexión sin datos sensibles: el mensaje nunca contiene la clave.</summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1710:Identifiers should have correct suffix",
    Justification = "Nombres en español: «Error…» en lugar del sufijo inglés «Exception».")]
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
/// Única fábrica de conexiones a la base de la caja. Cada conexión
/// sale cifrada con SQLite3 Multiple Ciphers en esquema compatible con SQLCipher v4, con los
/// pragmas de <c>00_pragmas.sql</c> aplicados y las funciones <c>sha256()</c> y
/// <c>ctx_sesion()</c> registradas. Sin <c>Pooling</c>: ninguna conexión hereda estado de otra.
/// </summary>
public sealed partial class FabricaConexiones
{
    /// <summary>Versión del esquema que entrega <c>database/sqlite/</c>.</summary>
    // El esquema contractual sustituye los saldos parciales por el diario de la cuenta.
    public const int VersionEsquemaActual = 15;

    /// <summary>
    /// Pragmas de cada conexión, en el orden de <c>database/sqlite/00_pragmas.sql</c>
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
    private static readonly JsonSerializerOptions OpcionesJsonConfiguracion = new() { WriteIndented = true };

    private readonly OpcionesConexion _opciones;
    private readonly Func<Guid?> _sesionActual;
    private ResultadoArranque? _arranque;

    /// <summary>Crea la fábrica.</summary>
    /// <param name="opciones">Ruta, clave y versión de esquema esperada.</param>
    /// <param name="sesionActual">Sesión de la operación en curso para <c>ctx_sesion</c>.</param>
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
    public ResultadoArranque VerificarArranque()
    {
        try
        {
            using var admision = AdquirirExclusionCompartida();
            return _arranque = VerificacionArranque.Verificar(this, admision);
        }
        catch (ErrorConexion error)
        {
            return new ResultadoArranque(
                EstadoArranque.Fallido,
                null,
                _opciones.VersionEsquemaEsperada,
                [error.Message]);
        }
    }

    /// <summary>Verifica el arranque bajo la exclusión exclusiva que ya posee la restauración.</summary>
    internal ResultadoArranque VerificarArranqueDuranteMantenimiento(ExclusionArchivoBase exclusion)
    {
        ValidarExclusion(exclusion, requiereExclusiva: true);
        return _arranque = VerificacionArranque.Verificar(this, exclusion);
    }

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
    /// Abre una conexión para administración técnica (respaldo y actualización).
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
    /// Rota la clave de cifrado: exige un respaldo cifrado verificado previo, aplica
    /// <c>PRAGMA rekey</c>, cierra, reabre con la clave nueva, comprueba que la anterior ya no abre y
    /// que la cabecera sigue sin texto plano. Devuelve las opciones con la clave nueva.
    /// </summary>
    /// <param name="claveNueva">Clave nueva en claro; el llamador la protege con DPAPI al guardarla.</param>
    /// <param name="rutaRespaldoVerificado">Respaldo cifrado de esta misma base, verificado previamente.</param>
    public OpcionesConexion RotarClave(string claveNueva, string rutaRespaldoVerificado)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(claveNueva);
        ArgumentException.ThrowIfNullOrWhiteSpace(rutaRespaldoVerificado);
        if (_opciones.SinCifradoParaPruebas)
        {
            throw new ErrorConexion("Una base sin cifrar no tiene clave que rotar.");
        }

        if (_opciones.Proteccion == ProteccionClave.Dpapi)
        {
            throw new ErrorConexion("La rotación directa no admite claves DPAPI; use RotarClaveYPersistirConfiguracion para registrar una ruta de recuperación JSON.");
        }

        if (_opciones.InyectarFallaRotacionDurable is not null)
        {
            throw new ErrorConexion("La rotación directa sin configuración JSON no admite intención durable; use RotarClaveYPersistirConfiguracion.");
        }

        return RotarClaveDirectamenteSinIntencion(claveNueva, rutaRespaldoVerificado);
    }

    private OpcionesConexion AplicarRekeyVerificado(string claveActual, string claveNueva, ExclusionArchivoBase exclusion)
    {
        var opcionesActuales = new OpcionesConexion
        {
            RutaBase = _opciones.RutaBase,
            ClaveBase = claveActual,
            Proteccion = ProteccionClave.Ninguna,
            VersionEsquemaEsperada = _opciones.VersionEsquemaEsperada,
        };

        var fabricaActual = new FabricaConexiones(opcionesActuales, _sesionActual);
        fabricaActual.VaciarWalSiExiste(exclusion);
        using (var conexion = fabricaActual.AbrirDuranteMantenimiento(exclusion))
        using (var comando = conexion.CreateCommand())
        {
            // Mismo esquema de cifrado que la apertura: SQLCipher v4 con legacy=4.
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

        using (var conClaveNueva = new FabricaConexiones(nuevas, _sesionActual).AbrirDuranteMantenimiento(exclusion))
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

    private static readonly Guid SesionInstalacion = Guid.Parse("01920000-0000-7000-8000-000000000001");

    /// <summary>Devuelve el esquema SQLite canónico embebido (<c>database/sqlite/schema.sql</c>).</summary>
    internal static string LeerEsquemaCanonico() => LeerRecursoEmbebido("SICAFIN.Esquema.schema.sql");

    /// <summary>Devuelve la semilla SQLite canónica embebida (<c>database/sqlite/semilla.sql</c>).</summary>
    internal static string LeerSemillaCanonica() => LeerRecursoEmbebido("SICAFIN.Esquema.semilla.sql");

    private static string LeerRecursoEmbebido(string nombre)
    {
        using var flujo = typeof(FabricaConexiones).Assembly.GetManifestResourceStream(nombre)
            ?? throw new InvalidOperationException($"Falta el recurso SQL embebido '{nombre}'.");
        using var lector = new StreamReader(flujo);
        return lector.ReadToEnd();
    }

    /// <summary>
    /// Crea e inicializa una base cifrada SQLite3MC (<c>sqlcipher</c> <c>legacy=4</c>) en
    /// <see cref="OpcionesConexion.RutaBase"/> directamente desde el esquema y la semilla canónicos
    /// embebidos (<c>schema.sql</c> + <c>semilla.sql</c>). Nunca sobrescribe un archivo existente.
    /// </summary>
    public static void InicializarBaseCifrada(OpcionesConexion opcionesDestino)
    {
        ArgumentNullException.ThrowIfNull(opcionesDestino);
        if (opcionesDestino.SinCifradoParaPruebas)
        {
            throw new ErrorConexion("No se permite inicializar una base operativa sin cifrado.");
        }

        var destino = Path.GetFullPath(opcionesDestino.RutaBase);
        if (File.Exists(destino))
        {
            throw new ErrorConexion("La base de datos destino ya existe; no se sobrescribe una base operativa.");
        }

        var clave = new FabricaConexiones(opcionesDestino, static () => null).ClaveEnClaro();
        if (clave.Contains('\0', StringComparison.Ordinal))
        {
            throw new ErrorConexion("La clave de cifrado contiene caracteres no permitidos.");
        }

        var carpeta = Path.GetDirectoryName(destino);
        if (!string.IsNullOrEmpty(carpeta))
        {
            Directory.CreateDirectory(carpeta);
        }

        var rutaTemporal = Path.Combine(
            carpeta ?? ".",
            $".{Path.GetFileName(destino)}.{Guid.CreateVersion7():N}.tmp");

        try
        {
            ConstruirBaseDesdeSqlCanonico(
                rutaTemporal,
                claveEnClaro: clave,
                versionEsquema: opcionesDestino.VersionEsquemaEsperada);

            if (VerificacionArranque.CabeceraEsTextoPlano(rutaTemporal))
            {
                throw new ErrorConexion("La base inicializada quedó sin cifrar tras crearla con SQLite3MC.");
            }

            var opcionesTemporal = new OpcionesConexion
            {
                RutaBase = rutaTemporal,
                ClaveBase = clave,
                Proteccion = ProteccionClave.Ninguna,
                VersionEsquemaEsperada = opcionesDestino.VersionEsquemaEsperada,
            };
            var arranque = new FabricaConexiones(opcionesTemporal, static () => null).VerificarArranque();
            if (arranque.Estado != EstadoArranque.Operativo)
            {
                throw new ErrorConexion(
                    "La base cifrada inicializada no superó la verificación de arranque: " + string.Join(" | ", arranque.Fallas));
            }

            File.Move(rutaTemporal, destino, overwrite: false);
        }
        catch
        {
            IntentarEliminarArchivo(rutaTemporal);
            IntentarEliminarArchivo(rutaTemporal + "-wal");
            IntentarEliminarArchivo(rutaTemporal + "-shm");
            IntentarEliminarArchivo(rutaTemporal + ".sicafin.lease");
            throw;
        }
        finally
        {
            IntentarEliminarArchivo(rutaTemporal + "-wal");
            IntentarEliminarArchivo(rutaTemporal + "-shm");
            IntentarEliminarArchivo(rutaTemporal + ".sicafin.lease");
        }
    }

    /// <summary>Construye una base sin cifrar desde el esquema y semilla embebidos (exclusivo para pruebas).</summary>
    internal static void CrearBaseSinCifrarParaPruebas(string rutaDestino, int? versionEsquema = null) =>
        ConstruirBaseDesdeSqlCanonico(rutaDestino, claveEnClaro: null, versionEsquema ?? VersionEsquemaActual);

    /// <summary>Construye una base cifrada desde el esquema y semilla embebidos (exclusivo para pruebas).</summary>
    internal static void CrearBaseCifradaParaPruebas(string rutaDestino, string claveEnClaro, int? versionEsquema = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(claveEnClaro);
        ConstruirBaseDesdeSqlCanonico(rutaDestino, claveEnClaro, versionEsquema ?? VersionEsquemaActual);
    }

    /// <summary>Construye una base cifrada con SQL explícito para probar migraciones entre versiones (exclusivo para pruebas).</summary>
    internal static void CrearBaseCifradaConSqlParaPruebas(
        string rutaDestino,
        string claveEnClaro,
        string schemaSql,
        string semillaSql,
        int versionEsquema)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(claveEnClaro);
        var carpeta = Path.GetDirectoryName(Path.GetFullPath(rutaDestino));
        if (!string.IsNullOrEmpty(carpeta))
        {
            Directory.CreateDirectory(carpeta);
        }

        var cadena = new SqliteConnectionStringBuilder(CadenaConexion(rutaDestino, claveEnClaro))
        {
            Mode = SqliteOpenMode.ReadWriteCreate,
        }.ToString();

        using var conexion = new SqliteConnection(cadena);
        conexion.Open();
        FuncionesSql.Registrar(conexion, static () => SesionInstalacion);
        EjecutarSentencia(conexion, $"PRAGMA application_id = 1129463873; PRAGMA foreign_keys = ON; PRAGMA user_version = {versionEsquema.ToString(System.Globalization.CultureInfo.InvariantCulture)};");
        EjecutarSentencia(conexion, schemaSql);
        EjecutarSentencia(conexion, semillaSql);
    }

    private static void ConstruirBaseDesdeSqlCanonico(string rutaDestino, string? claveEnClaro, int versionEsquema)
    {
        var carpeta = Path.GetDirectoryName(Path.GetFullPath(rutaDestino));
        if (!string.IsNullOrEmpty(carpeta))
        {
            Directory.CreateDirectory(carpeta);
        }

        var cadena = claveEnClaro is null
            ? new SqliteConnectionStringBuilder
            {
                DataSource = rutaDestino,
                Mode = SqliteOpenMode.ReadWriteCreate,
                Pooling = false,
            }.ToString()
            : new SqliteConnectionStringBuilder(CadenaConexion(rutaDestino, claveEnClaro))
            {
                Mode = SqliteOpenMode.ReadWriteCreate,
            }.ToString();

        using var conexion = new SqliteConnection(cadena);
        conexion.Open();
        FuncionesSql.Registrar(conexion, static () => SesionInstalacion);

        EjecutarSentencia(conexion, $"PRAGMA application_id = 1129463873; PRAGMA foreign_keys = ON; PRAGMA user_version = {versionEsquema.ToString(System.Globalization.CultureInfo.InvariantCulture)};");

        using (var transaccion = conexion.BeginTransaction(deferred: false))
        using (var comando = conexion.CreateCommand())
        {
            comando.Transaction = transaccion;
            comando.CommandText = LeerEsquemaCanonico();
            comando.ExecuteNonQuery();
            transaccion.Commit();
        }

        EjecutarSentencia(conexion, LeerSemillaCanonica());
        EjecutarSentencia(conexion, "PRAGMA auto_vacuum = INCREMENTAL; VACUUM; PRAGMA journal_mode = WAL;");
    }

    private static void EjecutarSentencia(SqliteConnection conexion, string sql)
    {
        using var comando = conexion.CreateCommand();
        comando.CommandText = sql;
        comando.ExecuteNonQuery();
    }

    /// <summary>
    /// Inicializa una base cifrada SQLite3MC (<c>sqlcipher</c> <c>legacy=4</c>) en
    /// <see cref="OpcionesConexion.RutaBase"/> a partir de una base semilla en texto plano.
    /// Nunca sobrescribe un archivo destino existente.
    /// </summary>
    public static void InicializarBaseCifradaDesdeSemilla(string rutaSemilla, OpcionesConexion opcionesDestino)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rutaSemilla);
        ArgumentNullException.ThrowIfNull(opcionesDestino);
        if (opcionesDestino.SinCifradoParaPruebas)
        {
            throw new ErrorConexion("No se permite inicializar una base operativa sin cifrado.");
        }

        var origen = Path.GetFullPath(rutaSemilla);
        if (!File.Exists(origen))
        {
            throw new ErrorConexion("No se encontró la base semilla especificada para inicializar la base cifrada.");
        }

        if (!VerificacionArranque.CabeceraEsTextoPlano(origen))
        {
            throw new ErrorConexion("La base semilla indicada no es un archivo SQLite sin cifrar válido.");
        }

        var destino = Path.GetFullPath(opcionesDestino.RutaBase);
        if (File.Exists(destino))
        {
            throw new ErrorConexion("La base de datos destino ya existe; no se sobrescribe una base operativa.");
        }

        var clave = new FabricaConexiones(opcionesDestino, static () => null).ClaveEnClaro();
        if (clave.Contains('\0', StringComparison.Ordinal))
        {
            throw new ErrorConexion("La clave de cifrado contiene caracteres no permitidos.");
        }

        var carpeta = Path.GetDirectoryName(destino);
        if (!string.IsNullOrEmpty(carpeta))
        {
            Directory.CreateDirectory(carpeta);
        }

        var rutaTemporal = Path.Combine(
            carpeta ?? ".",
            $".{Path.GetFileName(destino)}.{Guid.CreateVersion7():N}.tmp");

        try
        {
            File.Copy(origen, rutaTemporal, overwrite: false);
            try
            {
                using var conexion = new SqliteConnection(new SqliteConnectionStringBuilder
                {
                    DataSource = rutaTemporal,
                    Mode = SqliteOpenMode.ReadWrite,
                    Pooling = false,
                }.ToString());
                conexion.Open();
                using var comando = conexion.CreateCommand();
                comando.CommandText = $"PRAGMA cipher = 'sqlcipher'; PRAGMA legacy = 4; PRAGMA rekey = {Literal(clave)};";
                comando.ExecuteNonQuery();
            }
            catch (SqliteException ex)
            {
                throw new ErrorConexion("No se pudo cifrar la base semilla con SQLite3MC.", ex);
            }

            if (VerificacionArranque.CabeceraEsTextoPlano(rutaTemporal))
            {
                throw new ErrorConexion("La base inicializada quedó sin cifrar tras aplicar PRAGMA rekey.");
            }

            var opcionesTemporal = new OpcionesConexion
            {
                RutaBase = rutaTemporal,
                ClaveBase = clave,
                Proteccion = ProteccionClave.Ninguna,
                VersionEsquemaEsperada = opcionesDestino.VersionEsquemaEsperada,
            };
            var arranque = new FabricaConexiones(opcionesTemporal, static () => null).VerificarArranque();
            if (arranque.Estado != EstadoArranque.Operativo)
            {
                throw new ErrorConexion(
                    "La base cifrada inicializada no superó la verificación de arranque: " + string.Join(" | ", arranque.Fallas));
            }

            File.Move(rutaTemporal, destino, overwrite: false);
        }
        catch
        {
            IntentarEliminarArchivo(rutaTemporal);
            IntentarEliminarArchivo(rutaTemporal + "-wal");
            IntentarEliminarArchivo(rutaTemporal + "-shm");
            IntentarEliminarArchivo(rutaTemporal + ".sicafin.lease");
            throw;
        }
        finally
        {
            IntentarEliminarArchivo(rutaTemporal + "-wal");
            IntentarEliminarArchivo(rutaTemporal + "-shm");
            IntentarEliminarArchivo(rutaTemporal + ".sicafin.lease");
        }
    }

    /// <summary>
    /// Rota la clave de cifrado y actualiza atómicamente <c>Datos:ClaveBase</c> protegida
    /// con DPAPI en un archivo JSON de configuración mediante archivo temporal y copia <c>.bak</c>,
    /// revirtiendo la clave y la configuración si falla la persistencia.
    /// </summary>
    [SupportedOSPlatform("windows")]
    public OpcionesConexion RotarClaveYPersistirConfiguracion(
        string claveNueva,
        string rutaRespaldoVerificado,
        string rutaConfiguracionJson)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(claveNueva);
        ArgumentException.ThrowIfNullOrWhiteSpace(rutaRespaldoVerificado);
        ArgumentException.ThrowIfNullOrWhiteSpace(rutaConfiguracionJson);
        if (!OperatingSystem.IsWindows())
        {
            throw new ErrorConexion("La custodia DPAPI de configuración solo está disponible en Windows.");
        }

        if (_opciones.SinCifradoParaPruebas)
        {
            throw new ErrorConexion("Una base sin cifrar no tiene clave que rotar.");
        }

        return RotarClavePersistiendoConfiguracion(claveNueva, rutaRespaldoVerificado, rutaConfiguracionJson);
    }

    /// <summary>
    /// Crea o abre un archivo de respaldo destino cifrado (<c>cipher=sqlcipher&amp;legacy=4</c>) usando
    /// la clave configurada para copiar con <see cref="SqliteConnection.BackupDatabase(SqliteConnection)"/>.
    /// </summary>
    public SqliteConnection AbrirDestinoRespaldoCifrado(string rutaDestino)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rutaDestino);
        if (_opciones.SinCifradoParaPruebas)
        {
            throw new ErrorConexion("No se permite generar un respaldo desde una fábrica sin cifrado.");
        }

        var rutaCompleta = Path.GetFullPath(rutaDestino);
        var carpeta = Path.GetDirectoryName(rutaCompleta);
        if (!string.IsNullOrEmpty(carpeta))
        {
            Directory.CreateDirectory(carpeta);
        }

        var cadena = new SqliteConnectionStringBuilder(CadenaConexion(rutaCompleta, ClaveEnClaro(), cifrada: true))
        {
            Mode = SqliteOpenMode.ReadWriteCreate,
        }.ToString();

        var conexion = new SqliteConnection(cadena);
        try
        {
            conexion.Open();
            return conexion;
        }
        catch (SqliteException error)
        {
            conexion.Dispose();
            throw new ErrorConexion($"No se pudo crear el archivo cifrado de respaldo (SQLite Error {error.SqliteErrorCode}).", error);
        }
        catch
        {
            conexion.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Abre en modo solo lectura un archivo de respaldo cifrado usando la clave configurada y exige
    /// que su cabecera no esté en texto plano.
    /// </summary>
    public SqliteConnection AbrirRespaldoConClaveConfigurada(string rutaArchivo)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rutaArchivo);
        if (_opciones.SinCifradoParaPruebas)
        {
            throw new ErrorConexion("No se permite verificar respaldos desde una fábrica sin cifrado.");
        }

        if (!File.Exists(rutaArchivo))
        {
            throw new ErrorConexion("No existe el archivo de respaldo indicado.");
        }

        if (VerificacionArranque.CabeceraEsTextoPlano(rutaArchivo))
        {
            throw new ErrorConexion("El respaldo está sin cifrar: su encabezado es «SQLite format 3».");
        }

        var cadena = new SqliteConnectionStringBuilder(CadenaConexion(rutaArchivo, ClaveEnClaro(), cifrada: true))
        {
            Mode = SqliteOpenMode.ReadOnly,
        }.ToString();

        var conexion = new SqliteConnection(cadena);
        try
        {
            conexion.Open();
            using var comando = conexion.CreateCommand();
            comando.CommandText = "SELECT count(*) FROM sqlite_schema;";
            comando.ExecuteScalar();
            return conexion;
        }
        catch (SqliteException error)
        {
            conexion.Dispose();
            throw new ErrorConexion(
                error.SqliteErrorCode == 26
                    ? "El respaldo no abre con la clave configurada o no es una base válida (SQLite Error 26)."
                    : $"No se pudo abrir el respaldo (SQLite Error {error.SqliteErrorCode}).",
                error);
        }
        catch
        {
            conexion.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Intenta abrir el archivo indicado con la clave suministrada. Si el archivo está cifrado con
    /// otra clave, lanza <see cref="ErrorConexion"/> (SQLite Error 26).
    /// </summary>
    public static void IntentarAbrirConClave(string rutaArchivo, string clave)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rutaArchivo);
        ArgumentException.ThrowIfNullOrWhiteSpace(clave);

        var cadena = new SqliteConnectionStringBuilder(CadenaConexion(rutaArchivo, clave, cifrada: true))
        {
            Mode = SqliteOpenMode.ReadOnly,
        }.ToString();

        using var conexion = new SqliteConnection(cadena);
        try
        {
            conexion.Open();
            using var comando = conexion.CreateCommand();
            comando.CommandText = "SELECT count(*) FROM sqlite_schema;";
            comando.ExecuteScalar();
        }
        catch (SqliteException error)
        {
            throw new ErrorConexion(
                error.SqliteErrorCode == 26
                    ? "La clave suministrada no abre el archivo cifrado (SQLite Error 26)."
                    : $"No se pudo abrir el archivo cifrado (SQLite Error {error.SqliteErrorCode}).",
                error);
        }
    }

    /// <summary>
    /// Si la base principal existe y puede abrirse con la clave configurada, vacía el WAL mediante
    /// <c>PRAGMA wal_checkpoint(TRUNCATE);</c> antes de una restauración.
    /// </summary>
    public void VaciarWalSiExiste()
    {
        using var exclusion = AdquirirExclusionMantenimiento();
        VaciarWalSiExiste(exclusion);
    }

    /// <summary>Ejecuta y valida el checkpoint bajo la exclusión exclusiva de mantenimiento.</summary>
    internal void VaciarWalSiExiste(ExclusionArchivoBase exclusion)
    {
        ValidarExclusion(exclusion, requiereExclusiva: true);
        if (!File.Exists(_opciones.RutaBase) || _opciones.SinCifradoParaPruebas)
        {
            return;
        }

        using var conexion = AbrirDuranteMantenimiento(exclusion);
        using var comando = conexion.CreateCommand();
        comando.CommandText = "PRAGMA wal_checkpoint(TRUNCATE);";
        using var lector = comando.ExecuteReader();
        if (!lector.Read())
        {
            throw new ErrorConexion("SQLite no devolvió el estado de wal_checkpoint(TRUNCATE); no se reemplazó la base.");
        }

        var ocupado = lector.GetInt64(0);
        var marcosWal = lector.GetInt64(1);
        var marcosCopiados = lector.GetInt64(2);
        if (ocupado != 0 || (marcosWal != -1 && marcosWal != marcosCopiados))
        {
            throw new ErrorConexion("wal_checkpoint(TRUNCATE) no completó el vaciado (busy o marcos pendientes); no se reemplazó la base.");
        }
    }

    /// <summary>Protege una clave con DPAPI para guardarla en la configuración del servicio.</summary>
    [SupportedOSPlatform("windows")]
    public static string ProtegerClave(string clave)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(clave);
        return Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(clave), null, DataProtectionScope.CurrentUser));
    }

    /// <summary>Adquiere admisión compartida para una conexión o verificación de arranque.</summary>
    internal ExclusionArchivoBase AdquirirExclusionCompartida() => AdquirirExclusion(exclusiva: false);

    /// <summary>Adquiere exclusión exclusiva para una restauración y su verificación.</summary>
    internal ExclusionArchivoBase AdquirirExclusionMantenimiento() => AdquirirExclusion(exclusiva: true);

    /// <summary>Comprueba que la admisión pertenece a esta ruta canónica y sigue activa.</summary>
    internal void ValidarExclusion(ExclusionArchivoBase exclusion, bool requiereExclusiva)
    {
        ArgumentNullException.ThrowIfNull(exclusion);
        var comparacion = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (!exclusion.EstaActiva || !string.Equals(exclusion.RutaCanonica, Path.GetFullPath(_opciones.RutaBase), comparacion))
        {
            throw new ErrorConexion("La exclusión de archivo no está activa o no corresponde a esta base.");
        }

        if (requiereExclusiva && !exclusion.EsExclusiva)
        {
            throw new ErrorConexion("La operación requiere una exclusión exclusiva de mantenimiento.");
        }
    }

    private ExclusionArchivoBase AdquirirExclusion(bool exclusiva)
    {
        var rutaCanonica = Path.GetFullPath(_opciones.RutaBase);
        var rutaExclusion = rutaCanonica + ".sicafin.lease";
        try
        {
            var flujo = new FileStream(
                rutaExclusion,
                FileMode.OpenOrCreate,
                FileAccess.ReadWrite,
                exclusiva ? FileShare.None : FileShare.ReadWrite,
                bufferSize: 1,
                FileOptions.None);
            return new ExclusionArchivoBase(rutaCanonica, exclusiva, flujo);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or SecurityException)
        {
            throw new ErrorConexion(
                exclusiva
                    ? "No se pudo adquirir la exclusión exclusiva; hay conexiones activas o no se puede acceder al archivo de admisión."
                    : "No se pudo admitir una conexión: la base está en mantenimiento o el archivo de admisión no está disponible.",
                error);
        }
    }

    /// <summary>Abre, aplica la clave, los pragmas y las funciones, sin mirar el estado de arranque.</summary>
    internal SqliteConnection AbrirSinVerificar()
    {
        var exclusion = AdquirirExclusionCompartida();
        return AbrirSinVerificar(exclusion, liberarExclusionAlCerrar: true);
    }

    /// <summary>Abre explícitamente mientras una operación de mantenimiento conserva la exclusión exclusiva.</summary>
    internal SqliteConnection AbrirDuranteMantenimiento(ExclusionArchivoBase exclusion)
    {
        ValidarExclusion(exclusion, requiereExclusiva: true);
        return AbrirSinVerificar(exclusion, liberarExclusionAlCerrar: false);
    }

    /// <summary>Abre bajo una admisión ya validada (compartida para arranque o exclusiva para mantenimiento).</summary>
    internal SqliteConnection AbrirDuranteExclusion(ExclusionArchivoBase exclusion)
    {
        ValidarExclusion(exclusion, requiereExclusiva: false);
        return AbrirSinVerificar(exclusion, liberarExclusionAlCerrar: false);
    }

    private SqliteConnection AbrirSinVerificar(ExclusionArchivoBase exclusion, bool liberarExclusionAlCerrar)
    {
        SqliteConnection? conexion = null;
        try
        {
            conexion = new SqliteConnection(CadenaConexion(_opciones.SinCifradoParaPruebas ? null : ClaveEnClaro()));
            conexion.Open();
            if (liberarExclusionAlCerrar)
            {
                conexion.Disposed += (_, _) => exclusion.Dispose();
            }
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
            conexion?.Dispose();
            if (liberarExclusionAlCerrar)
            {
                exclusion.Dispose();
            }

            throw new ErrorConexion(
                error.SqliteErrorCode == 26
                    ? "No se pudo abrir la base: la clave no corresponde o el archivo no es una base de SICAFIN (SQLite Error 26)."
                    : $"No se pudo abrir la base (SQLite Error {error.SqliteErrorCode}).",
                error);
        }
        catch
        {
            conexion?.Dispose();
            if (liberarExclusionAlCerrar)
            {
                exclusion.Dispose();
            }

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

    private static void IntentarEliminarArchivo(string ruta)
    {
        try
        {
            if (File.Exists(ruta))
            {
                File.Delete(ruta);
            }
        }
        catch (IOException)
        {
            // Limpieza de archivo temporal tras fallo.
        }
    }
}


/// <summary>Handle de admisión a un archivo de base; el archivo de exclusión permanece en disco.</summary>
internal sealed class ExclusionArchivoBase : IDisposable
{
    private readonly FileStream _flujo;
    private int _liberada;

    internal ExclusionArchivoBase(string rutaCanonica, bool esExclusiva, FileStream flujo)
    {
        RutaCanonica = rutaCanonica;
        EsExclusiva = esExclusiva;
        _flujo = flujo;
    }

    internal string RutaCanonica { get; }

    internal bool EsExclusiva { get; }

    internal bool EstaActiva => Volatile.Read(ref _liberada) == 0;

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _liberada, 1) == 0)
        {
            _flujo.Dispose();
        }
    }
}
