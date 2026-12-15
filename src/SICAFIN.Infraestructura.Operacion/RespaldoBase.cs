using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Dominio.Comun;

using SICAFIN.Infraestructura.Datos.Conexion;

namespace SICAFIN.Infraestructura.Operacion;

/// <summary>
/// Implementación operativa de respaldo en línea cifrado, verificación de integridad, restauración
/// y custodia dividida en dos custodios.
/// </summary>
public sealed class RespaldoBase : IRespaldoBase
{
    /// <summary>Ventana máxima RPO por defecto definida por (30 minutos).</summary>
    public static readonly TimeSpan VentanaRpoPorDefecto = TimeSpan.FromMinutes(30);

    /// <summary>Prefijo versionado para fragmentos de clave divididos en dos custodios.</summary>
    public const string PrefijoCustodia = "SICAFIN-K1:";

    private static readonly JsonSerializerOptions OpcionesJsonMetadato = new() { WriteIndented = true };

    private readonly FabricaConexiones _fabrica;
    private readonly TimeProvider _reloj;
    private readonly TimeSpan _ventanaRpo;
    private readonly string _directorioArchivos;
    private readonly Lock _sincronizacion = new();
    private MetadatoRespaldoRpo? _ultimoRespaldo;

    /// <summary>Crea el servicio de respaldo con la ventana RPO por defecto de 30 minutos.</summary>
    /// <param name="fabrica">Fábrica única de conexiones cifradas.</param>
    /// <param name="reloj">Reloj del sistema o de pruebas para evaluar el RPO.</param>
    /// <param name="directorioArchivos">Carpeta de respaldos digitales binarios asociada a la base.</param>
    public RespaldoBase(FabricaConexiones fabrica, TimeProvider reloj, string? directorioArchivos = null)
        : this(fabrica, reloj, VentanaRpoPorDefecto, directorioArchivos)
    {
    }

    private RespaldoBase(FabricaConexiones fabrica, TimeProvider reloj, TimeSpan ventanaRpo, string? directorioArchivos = null)
    {
        ArgumentNullException.ThrowIfNull(fabrica);
        ArgumentNullException.ThrowIfNull(reloj);
        if (ventanaRpo <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(ventanaRpo), "La ventana RPO debe ser positiva.");
        }

        _fabrica = fabrica;
        _reloj = reloj;
        _ventanaRpo = ventanaRpo;
        _directorioArchivos = ResolverDirectorioArchivos(fabrica, directorioArchivos);
    }

    /// <summary>Crea una instancia con una ventana RPO explícita.</summary>
    public static RespaldoBase ConVentanaRpo(FabricaConexiones fabrica, TimeProvider reloj, TimeSpan ventanaRpo, string? directorioArchivos = null) =>
        new(fabrica, reloj, ventanaRpo, directorioArchivos);

    /// <inheritdoc />
    public async Task<Resultado<RespaldoVerificado>> GenerarCopia(string destino, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(destino))
        {
            return Error.Funcional("E-OPE-RESPALDO-RUTA", "Indique una ruta válida para guardar el respaldo cifrado.");
        }

        var destinoCompleto = Path.GetFullPath(destino);
        var rutaBase = Path.GetFullPath(_fabrica.Opciones.RutaBase);
        if (DestinoInterfiereConBase(destinoCompleto, rutaBase))
        {
            return Error.Funcional("E-OPE-RESPALDO-RUTA", "El destino del respaldo interfiere con la base activa o sus archivos operativos.");
        }

        var arranque = _fabrica.Arranque ?? _fabrica.VerificarArranque();
        if (arranque.Estado == EstadoArranque.Fallido)
        {
            return Error.Tecnico("E-OPE-RESPALDO-ARRANQUE", "La base de datos no superó la verificación de arranque; no es posible generar el respaldo.");
        }

        var carpetaDestino = Path.GetDirectoryName(destinoCompleto);
        if (string.IsNullOrEmpty(carpetaDestino))
        {
            return Error.Funcional("E-OPE-RESPALDO-RUTA", "No se pudo determinar el directorio del respaldo.");
        }

        var rutaTemporal = Path.Combine(carpetaDestino, $".{Path.GetFileName(destinoCompleto)}.{Guid.CreateVersion7():N}.tmp");
        var rutaZipDestino = ObtenerRutaPaqueteArchivos(destinoCompleto);
        var rutaZipTemporal = Path.Combine(carpetaDestino, $".{Path.GetFileName(rutaZipDestino)}.{Guid.CreateVersion7():N}.tmp");

        try
        {
            Directory.CreateDirectory(carpetaDestino);
            using (var origen = _fabrica.AbrirAdministracionTecnica())
            using (var conexionDestino = _fabrica.AbrirDestinoRespaldoCifrado(rutaTemporal))
            {
                origen.BackupDatabase(conexionDestino);
                using var modoDiario = conexionDestino.CreateCommand();
                modoDiario.CommandText = "PRAGMA journal_mode = DELETE;";
                if (!string.Equals(Convert.ToString(modoDiario.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture), "delete", StringComparison.OrdinalIgnoreCase))
                {
                    return Error.Tecnico("E-OPE-RESPALDO-INTEGRIDAD", "No fue posible generar una imagen de respaldo autónoma.");
                }
            }

            ct.ThrowIfCancellationRequested();

            if (VerificacionArranque.CabeceraEsTextoPlano(rutaTemporal))
            {
                return Error.Tecnico("E-OPE-RESPALDO-TEXTO-PLANO", "El respaldo generado quedó con cabecera en texto plano.");
            }

            using (var verificacion = _fabrica.AbrirRespaldoConClaveConfigurada(rutaTemporal))
            {
                if (!ContenidoRespaldoValido(verificacion))
                {
                    return Error.Tecnico("E-OPE-RESPALDO-INTEGRIDAD", "El respaldo generado no superó integridad, llaves foráneas o cadena de bitácora.");
                }

                var versionRespaldo = VerificacionArranque.ObtenerVersionEsquema(verificacion);
                if (versionRespaldo < 0 || (_fabrica.Opciones.VersionEsquemaEsperada > 0 && versionRespaldo > _fabrica.Opciones.VersionEsquemaEsperada))
                {
                    return Error.Tecnico("E-OPE-RESPALDO-VERSION", $"La versión de esquema del respaldo ({versionRespaldo}) no es válida.");
                }
            }

            var huella = await CalcularSha256Minusculo(rutaTemporal, ct).ConfigureAwait(false);
            ColocarArchivoAtomico(rutaTemporal, destinoCompleto);
            EmpaquetarArchivosDigitales(rutaZipTemporal, rutaZipDestino);

            var ahoraUtc = _reloj.GetUtcNow();
            RegistrarUltimoRespaldo(new MetadatoRespaldoRpo(destinoCompleto, huella, ahoraUtc));

            return Resultado<RespaldoVerificado>.Exito(
                new RespaldoVerificado(destinoCompleto, huella, ahoraUtc, CabeceraCifradaVerificada: true));
        }
        catch (ErrorConexion error)
        {
            return Error.Tecnico("E-OPE-RESPALDO-CONEXION", error.Message);
        }
        catch (SqliteException error)
        {
            return Error.Tecnico("E-OPE-RESPALDO-MOTOR", $"No se pudo generar el respaldo cifrado (SQLite Error {error.SqliteErrorCode}).");
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return Error.Tecnico("E-OPE-RESPALDO-IO", "No se pudo escribir el archivo de respaldo.");
        }
        finally
        {
            IntentarEliminar(rutaTemporal);
            IntentarEliminar(rutaZipTemporal);
        }
    }

    /// <inheritdoc />
    public async Task<Resultado<bool>> VerificarCopia(string ruta, string huellaEsperada, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        var origen = ValidarRutaRespaldo(ruta, huellaEsperada);
        if (origen.EsFallo)
        {
            return origen.Error;
        }

        try
        {
            using var guardaOrigen = AbrirRespaldoEstable(origen.Valor);
            if (VerificacionArranque.CabeceraEsTextoPlano(origen.Valor))
            {
                return Error.Funcional("E-OPE-RESPALDO-TEXTO-PLANO", "El respaldo está sin cifrar: su cabecera inicia con «SQLite format 3».");
            }

            using var imagen = await ImagenRespaldo.Crear(origen.Valor, ct).ConfigureAwait(false);
            return await VerificarCopiaEstable(imagen.Ruta, huellaEsperada, ct).ConfigureAwait(false);
        }
        catch (IOException error)
        {
            return Error.Tecnico("E-OPE-RESPALDO-IO", $"No se pudo leer el respaldo: {error.Message}");
        }
    }

    private async Task<Resultado<bool>> VerificarCopiaEstable(string ruta, string huellaEsperada, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var origen = ValidarRutaRespaldo(ruta, huellaEsperada);
        if (origen.EsFallo)
        {
            return origen.Error;
        }

        var rutaCompleta = origen.Valor;
        try
        {
            using var lectura = AbrirRespaldoEstable(rutaCompleta);
            if (VerificacionArranque.CabeceraEsTextoPlano(rutaCompleta))
            {
                return Error.Funcional("E-OPE-RESPALDO-TEXTO-PLANO", "El respaldo está sin cifrar: su cabecera inicia con «SQLite format 3».");
            }

            var huellaCalculada = Convert.ToHexStringLower(
                await SHA256.HashDataAsync(lectura, ct).ConfigureAwait(false));
            if (!string.Equals(huellaCalculada, huellaEsperada.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return Error.Funcional("E-OPE-RESPALDO-HUELLA", "La huella SHA-256 del respaldo no coincide con la esperada.");
            }

            using (var conexion = _fabrica.AbrirRespaldoConClaveConfigurada(rutaCompleta))
            {
                using var modoDiario = conexion.CreateCommand();
                modoDiario.CommandText = "PRAGMA journal_mode;";
                if (string.Equals(Convert.ToString(modoDiario.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture), "wal", StringComparison.OrdinalIgnoreCase))
                {
                    return Error.Funcional("E-OPE-RESPALDO-NO-AUTONOMO", "El respaldo depende del modo WAL y no es una imagen autónoma.");
                }

                if (!ContenidoRespaldoValido(conexion))
                {
                    return Error.Tecnico("E-OPE-RESPALDO-INTEGRIDAD", "El respaldo no superó integridad, llaves foráneas o cadena de bitácora.");
                }

                var version = VerificacionArranque.ObtenerVersionEsquema(conexion);
                if (version < 0)
                {
                    return Error.Tecnico("E-OPE-RESPALDO-VERSION", "El respaldo no tiene una versión de esquema válida.");
                }
            }

            // Comprobación obligatoria: otra clave distinta debe fallar con ErrorConexion.
            var claveErronea = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
            var rechazoOtraClave = false;
            try
            {
                FabricaConexiones.IntentarAbrirConClave(rutaCompleta, claveErronea);
            }
            catch (ErrorConexion)
            {
                rechazoOtraClave = true;
            }

            if (!rechazoOtraClave)
            {
                return Error.Tecnico("E-OPE-RESPALDO-CLAVE-DEBIL", "El respaldo se dejó abrir con una clave distinta a la configurada.");
            }

            if (ValidarPaqueteArchivosSiExiste(ObtenerRutaPaqueteArchivos(rutaCompleta)) is { } errorPaquete)
            {
                return errorPaquete;
            }

            return Resultado<bool>.Exito(true);
        }
        catch (ErrorConexion error)
        {
            return Error.Tecnico("E-OPE-RESPALDO-CLAVE", error.Message);
        }
        catch (SqliteException error)
        {
            return Error.Tecnico("E-OPE-RESPALDO-MOTOR", $"No se pudo verificar el respaldo (SQLite Error {error.SqliteErrorCode}).");
        }
        catch (IOException error)
        {
            return Error.Tecnico("E-OPE-RESPALDO-IO", $"No se pudo leer el respaldo: {error.Message}");
        }
    }

    /// <inheritdoc />
    public async Task<Resultado> Restaurar(string ruta, string huellaEsperada, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        var origenRespaldo = ValidarRutaRespaldo(ruta, huellaEsperada);
        if (origenRespaldo.EsFallo)
        {
            return Resultado.Fallo(origenRespaldo.Error);
        }

        var rutaRespaldo = origenRespaldo.Valor;
        var rutaBase = Path.GetFullPath(_fabrica.Opciones.RutaBase);
        var carpetaBase = Path.GetDirectoryName(rutaBase);
        if (string.IsNullOrEmpty(carpetaBase))
        {
            return Error.Funcional("E-OPE-RESPALDO-RUTA", "No se pudo determinar el directorio destino de la base.");
        }

        var rutaTemporal = Path.Combine(carpetaBase, $".{Path.GetFileName(rutaBase)}.{Guid.CreateVersion7():N}.restore.tmp");
        var rutaBak = rutaBase + ".restore.bak";
        var rutaZipOrigen = ObtenerRutaPaqueteArchivos(rutaRespaldo);
        var carpetaArchivosTmp = _directorioArchivos + $".{Guid.CreateVersion7():N}.restore.tmp";
        var carpetaArchivosBak = _directorioArchivos + ".restore.bak";

        try
        {
            using var guardaOrigen = AbrirRespaldoEstable(rutaRespaldo);
            if (VerificacionArranque.CabeceraEsTextoPlano(rutaRespaldo))
            {
                return Error.Funcional("E-OPE-RESPALDO-TEXTO-PLANO", "El respaldo está sin cifrar: su cabecera inicia con «SQLite format 3».");
            }

            // La misma imagen aislada se verifica y se consume; SQLite no incorpora auxiliares del origen.
            using (var imagen = await ImagenRespaldo.Crear(rutaRespaldo, ct).ConfigureAwait(false))
            using (AbrirRespaldoEstable(imagen.Ruta))
            {
                var verificacion = await VerificarCopiaEstable(imagen.Ruta, huellaEsperada, ct).ConfigureAwait(false);
                if (verificacion.EsFallo)
                {
                    return Resultado.Fallo(verificacion.Error);
                }

                using var origen = _fabrica.AbrirRespaldoConClaveConfigurada(imagen.Ruta);
                using var destino = _fabrica.AbrirDestinoRespaldoCifrado(rutaTemporal);
                origen.BackupDatabase(destino);
            }

            if (VerificacionArranque.CabeceraEsTextoPlano(rutaTemporal))
            {
                return Error.Tecnico("E-OPE-RESTAURACION-TEXTO-PLANO", "La base restaurada quedó sin cifrar.");
            }

            using (var verificacionDestino = _fabrica.AbrirRespaldoConClaveConfigurada(rutaTemporal))
            {
                if (!ContenidoRespaldoValido(verificacionDestino))
                {
                    return Error.Tecnico("E-OPE-RESTAURACION-INTEGRIDAD", "La base restaurada no superó integridad, llaves foráneas o cadena de bitácora.");
                }
            }

            ExclusionArchivoBase exclusion;
            try
            {
                exclusion = _fabrica.AdquirirExclusionMantenimiento();
            }
            catch (ErrorConexion error)
            {
                return Error.Tecnico("E-OPE-RESTAURACION-EXCLUSION", error.Message);
            }

            using (exclusion)
            {
                try
                {
                    // Toda restauración ejecuta y comprueba wal_checkpoint(TRUNCATE) antes del reemplazo.
                    _fabrica.VaciarWalSiExiste(exclusion);
                }
                catch (ErrorConexion error)
                {
                    return Error.Tecnico("E-OPE-RESTAURACION-CHECKPOINT", error.Message);
                }
                catch (SqliteException error)
                {
                    return Error.Tecnico("E-OPE-RESTAURACION-CHECKPOINT", $"wal_checkpoint(TRUNCATE) falló (SQLite Error {error.SqliteErrorCode}); no se reemplazó la base.");
                }

                var existiaBase = File.Exists(rutaBase);
                if (existiaBase)
                {
                    File.Replace(rutaTemporal, rutaBase, rutaBak, ignoreMetadataErrors: true);
                }
                else
                {
                    File.Move(rutaTemporal, rutaBase);
                }

                var reemplazoArchivos = PrepararYReemplazarArchivosDigitales(rutaZipOrigen, carpetaArchivosTmp, carpetaArchivosBak);

                var arranque = _fabrica.VerificarArranqueDuranteMantenimiento(exclusion);
                if (arranque.Estado == EstadoArranque.Fallido)
                {
                    if (existiaBase && File.Exists(rutaBak))
                    {
                        File.Copy(rutaBak, rutaBase, overwrite: true);
                        _fabrica.VerificarArranqueDuranteMantenimiento(exclusion);
                    }

                    if (reemplazoArchivos)
                    {
                        RevertirArchivosDigitales(carpetaArchivosBak);
                    }

                    return Error.Tecnico("E-OPE-RESTAURACION-ARRANQUE", "La base restaurada no superó la verificación de arranque.");
                }

                IntentarEliminar(rutaBak);
                IntentarEliminarDirectorio(carpetaArchivosBak);
                return Resultado.Exito();
            }
        }
        catch (ErrorConexion error)
        {
            return Error.Tecnico("E-OPE-RESTAURACION-CONEXION", error.Message);
        }
        catch (SqliteException error)
        {
            return Error.Tecnico("E-OPE-RESTAURACION-MOTOR", $"No se pudo restaurar la base (SQLite Error {error.SqliteErrorCode}).");
        }
        catch (IOException error)
        {
            // No se mueve el respaldo de recuperación después de liberar la exclusión; se conserva para recuperación controlada.
            return Error.Tecnico("E-OPE-RESTAURACION-IO", $"No se pudo reemplazar el archivo de la base: {error.Message}");
        }
        finally
        {
            IntentarEliminar(rutaTemporal);
            IntentarEliminarDirectorio(carpetaArchivosTmp);
        }
    }

    /// <inheritdoc />
    public async Task<bool> HayRespaldoVigente(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        MetadatoRespaldoRpo? metadato;
        lock (_sincronizacion)
        {
            metadato = _ultimoRespaldo ?? LeerMetadatoDisco();
        }

        if (metadato is null)
        {
            return false;
        }

        var transcurrido = _reloj.GetUtcNow() - metadato.GeneradoEnUtc;
        if (transcurrido < TimeSpan.Zero || transcurrido > _ventanaRpo)
        {
            return false;
        }

        try
        {
            if (!File.Exists(metadato.Ruta) || VerificacionArranque.CabeceraEsTextoPlano(metadato.Ruta))
            {
                return false;
            }

            var verificacion = await VerificarCopia(metadato.Ruta, metadato.HuellaSha256, ct).ConfigureAwait(false);
            return verificacion.EsExito && verificacion.Valor;
        }
        catch (Exception error) when (error is ErrorConexion or SqliteException or IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
    /// <summary>
    /// Divide una clave en dos fragmentos criptográficos XOR independientes para custodia dual
    /// con prefijo versionado <c>SICAFIN-K1:</c> y suma
    /// SHA-256 interna para verificar integridad al reconstruir.
    /// </summary>
    public static (string Custodio1, string Custodio2) PartirClaveEnDosCustodios(string clave)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(clave);

        var claveBytes = Encoding.UTF8.GetBytes(clave);
        var payload = new byte[claveBytes.Length + SHA256.HashSizeInBytes];
        var mascara = new byte[payload.Length];
        var bloque1 = new byte[1 + payload.Length];
        var bloque2 = new byte[1 + payload.Length];

        try
        {
            claveBytes.CopyTo(payload, 0);
            SHA256.HashData(claveBytes, payload.AsSpan(claveBytes.Length));
            RandomNumberGenerator.Fill(mascara);

            bloque1[0] = 0x01;
            bloque2[0] = 0x02;
            for (var i = 0; i < payload.Length; i++)
            {
                bloque1[1 + i] = mascara[i];
                bloque2[1 + i] = (byte)(payload[i] ^ mascara[i]);
            }

            return (
                PrefijoCustodia + Convert.ToBase64String(bloque1),
                PrefijoCustodia + Convert.ToBase64String(bloque2));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(claveBytes);
            CryptographicOperations.ZeroMemory(payload);
            CryptographicOperations.ZeroMemory(mascara);
            CryptographicOperations.ZeroMemory(bloque1);
            CryptographicOperations.ZeroMemory(bloque2);
        }
    }

    /// <summary>
    /// Reconstruye la clave original a partir de los dos fragmentos de custodios con prefijo
    /// <c>SICAFIN-K1:</c> y verifica su integridad mediante SHA-256.
    /// </summary>
    public static string ReconstruirClaveDesdeCustodios(string fragmentoCustodio1, string fragmentoCustodio2)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fragmentoCustodio1);
        ArgumentException.ThrowIfNullOrWhiteSpace(fragmentoCustodio2);

        var bloque1 = DecodificarFragmento(fragmentoCustodio1, nameof(fragmentoCustodio1));
        var bloque2 = DecodificarFragmento(fragmentoCustodio2, nameof(fragmentoCustodio2));
        var reconstruido = Array.Empty<byte>();
        var hashCalculado = new byte[SHA256.HashSizeInBytes];

        try
        {
            if (bloque1.Length != bloque2.Length || bloque1.Length <= 1 + SHA256.HashSizeInBytes)
            {
                throw new CryptographicException("Los fragmentos de los custodios no tienen longitud compatible.");
            }

            var indice1 = bloque1[0];
            var indice2 = bloque2[0];
            if (!((indice1 == 0x01 && indice2 == 0x02) || (indice1 == 0x02 && indice2 == 0x01)))
            {
                throw new CryptographicException("Se requieren dos fragmentos distintos (custodio 1 y custodio 2).");
            }

            var longitudPayload = bloque1.Length - 1;
            reconstruido = new byte[longitudPayload];
            for (var i = 0; i < longitudPayload; i++)
            {
                reconstruido[i] = (byte)(bloque1[1 + i] ^ bloque2[1 + i]);
            }

            var longitudClave = longitudPayload - SHA256.HashSizeInBytes;
            var claveSpan = reconstruido.AsSpan(0, longitudClave);
            var hashEsperado = reconstruido.AsSpan(longitudClave, SHA256.HashSizeInBytes);
            SHA256.HashData(claveSpan, hashCalculado);

            if (!CryptographicOperations.FixedTimeEquals(hashCalculado, hashEsperado))
            {
                throw new CryptographicException("La validación SHA-256 de la clave reconstruida falló.");
            }

            return Encoding.UTF8.GetString(claveSpan);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bloque1);
            CryptographicOperations.ZeroMemory(bloque2);
            CryptographicOperations.ZeroMemory(reconstruido);
            CryptographicOperations.ZeroMemory(hashCalculado);
        }
    }

    private static byte[] DecodificarFragmento(string fragmento, string nombreParametro)
    {
        var limpio = fragmento.Trim();
        if (!limpio.StartsWith(PrefijoCustodia, StringComparison.Ordinal))
        {
            throw new FormatException($"El fragmento {nombreParametro} no tiene el prefijo versionado {PrefijoCustodia}.");
        }

        var contenido = limpio[PrefijoCustodia.Length..];
        try
        {
            return Convert.FromBase64String(contenido);
        }
        catch (FormatException error)
        {
            throw new FormatException($"El fragmento {nombreParametro} no contiene Base64 válido.", error);
        }
    }

    private static bool ContenidoRespaldoValido(SqliteConnection conexion)
    {
        if (!VerificacionArranque.EsIntegridadOk(conexion))
        {
            return false;
        }

        using (var foreignKeys = conexion.CreateCommand())
        {
            foreignKeys.CommandText = "PRAGMA foreign_key_check;";
            using var resultado = foreignKeys.ExecuteReader();
            if (resultado.Read())
            {
                return false;
            }
        }

        FuncionesSql.Registrar(conexion, static () => null);
        using var bitacora = conexion.CreateCommand();
        bitacora.CommandText = "SELECT count(*) FROM v_aud_cadena_rota;";
        return Convert.ToInt64(bitacora.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture) == 0;
    }
    private static bool DestinoInterfiereConBase(string destino, string rutaBase)
    {
        var protegidas = new[]
        {
            rutaBase,
            rutaBase + "-wal",
            rutaBase + "-shm",
            rutaBase + "-journal",
            rutaBase + ".sicafin.lease",
            rutaBase + ".sicafin.rotacion-pendiente.dpapi",
            rutaBase + ".restore.bak",
            Path.ChangeExtension(rutaBase, ".rpo.json"),
        };
        foreach (var candidata in new[] { destino, destino + ".bak" })
        {
            if (protegidas.Any(protegida => string.Equals(candidata, protegida, StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }
        }

        // No se admiten rutas con enlaces: una comparación textual no identifica sus destinos.
        foreach (var ruta in new[] { destino, rutaBase })
        {
            for (var actual = ruta; actual is not null; actual = Path.GetDirectoryName(actual))
            {
                if ((File.Exists(actual) || Directory.Exists(actual)) &&
                    (File.GetAttributes(actual) & FileAttributes.ReparsePoint) != 0)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private sealed class ImagenRespaldo(string carpeta, string ruta) : IDisposable
    {
        public string Ruta { get; } = ruta;

        public static async Task<ImagenRespaldo> Crear(string origen, CancellationToken ct)
        {
            var carpeta = Path.Combine(Path.GetTempPath(), $"sicafin-respaldo-{Guid.CreateVersion7():N}");
            Directory.CreateDirectory(carpeta);
            var imagen = new ImagenRespaldo(carpeta, Path.Combine(carpeta, "imagen.db"));
            try
            {
                using var lectura = AbrirRespaldoEstable(origen);
                using var escritura = new FileStream(imagen.Ruta, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true);
                await lectura.CopyToAsync(escritura, ct).ConfigureAwait(false);
                return imagen;
            }
            catch
            {
                imagen.Dispose();
                throw;
            }
        }

        public void Dispose()
        {
            foreach (var archivo in new[] { Ruta, Ruta + "-wal", Ruta + "-shm", Ruta + "-journal" })
            {
                IntentarEliminar(archivo);
            }

            try
            {
                Directory.Delete(carpeta);
            }
            catch (IOException)
            {
                // La limpieza no modifica ni sustituye la base activa.
            }
        }
    }

    private static Resultado<string> ValidarRutaRespaldo(string ruta, string huellaEsperada)
    {
        if (string.IsNullOrWhiteSpace(ruta) || string.IsNullOrWhiteSpace(huellaEsperada))
        {
            return Error.Funcional("E-OPE-RESPALDO-PARAMETROS", "Indique la ruta y la huella SHA-256 esperada del respaldo.");
        }

        var rutaCompleta = Path.GetFullPath(ruta);
        if (!File.Exists(rutaCompleta))
        {
            return Error.Funcional("E-OPE-RESPALDO-NO-ENCONTRADO", "No existe el archivo de respaldo indicado.");
        }

        if (File.Exists(rutaCompleta + "-wal") || File.Exists(rutaCompleta + "-journal"))
        {
            return Error.Funcional("E-OPE-RESPALDO-NO-AUTONOMO", "El respaldo tiene archivos de recuperación y no es una imagen autónoma.");
        }

        return Resultado<string>.Exito(rutaCompleta);
    }

    private static FileStream AbrirRespaldoEstable(string ruta) =>
        new(ruta, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);

    private static async Task<string> CalcularSha256Minusculo(string ruta, CancellationToken ct)
    {
        using var flujo = AbrirRespaldoEstable(ruta);
        var hash = await SHA256.HashDataAsync(flujo, ct).ConfigureAwait(false);
        return Convert.ToHexStringLower(hash);
    }

    private static void ColocarArchivoAtomico(string origenTemporal, string destinoFinal)
    {
        if (!File.Exists(destinoFinal))
        {
            File.Move(origenTemporal, destinoFinal);
            return;
        }

        var respaldoAnterior = destinoFinal + ".bak";
        File.Replace(origenTemporal, destinoFinal, respaldoAnterior, ignoreMetadataErrors: true);
        IntentarEliminar(respaldoAnterior);
    }

    private static void IntentarEliminar(string ruta)
    {
        try
        {
            if (File.Exists(ruta))
            {
                File.Delete(ruta);
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // Limpieza auxiliar de temporales.
        }
    }

    private string RutaMetadatoRpo => Path.ChangeExtension(Path.GetFullPath(_fabrica.Opciones.RutaBase), ".rpo.json");

    private static string ResolverDirectorioArchivos(FabricaConexiones fabrica, string? directorioArchivos)
    {
        if (!string.IsNullOrWhiteSpace(directorioArchivos))
        {
            return Path.GetFullPath(directorioArchivos);
        }

        var carpetaBase = Path.GetDirectoryName(Path.GetFullPath(fabrica.Opciones.RutaBase)) ?? AppContext.BaseDirectory;
        return Path.Combine(carpetaBase, "archivos_digitales");
    }

    private static string ObtenerRutaPaqueteArchivos(string rutaRespaldo) => $"{rutaRespaldo}.archivos.zip";

    private void EmpaquetarArchivosDigitales(string rutaZipTemporal, string rutaZipDestino)
    {
        if (!Directory.Exists(_directorioArchivos))
        {
            IntentarEliminar(rutaZipDestino);
            return;
        }

        var archivos = Directory.GetFiles(_directorioArchivos, "*", SearchOption.AllDirectories);
        if (archivos.Length == 0)
        {
            IntentarEliminar(rutaZipDestino);
            return;
        }

        using (var archivoZip = ZipFile.Open(rutaZipTemporal, ZipArchiveMode.Create))
        {
            foreach (var archivo in archivos)
            {
                var entrada = Path.GetRelativePath(_directorioArchivos, archivo).Replace('\\', '/');
                archivoZip.CreateEntryFromFile(archivo, entrada, CompressionLevel.Optimal);
            }
        }

        ColocarArchivoAtomico(rutaZipTemporal, rutaZipDestino);
    }

    private static Error? ValidarPaqueteArchivosSiExiste(string rutaZip)
    {
        if (!File.Exists(rutaZip))
        {
            return null;
        }

        try
        {
            using var zip = ZipFile.OpenRead(rutaZip);
            var baseSimulada = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "sicafin-verif-zip")) + Path.DirectorySeparatorChar;
            foreach (var entrada in zip.Entries)
            {
                var destino = Path.GetFullPath(Path.Combine(baseSimulada, entrada.FullName));
                if (!destino.StartsWith(baseSimulada, StringComparison.OrdinalIgnoreCase))
                {
                    return Error.Tecnico("E-OPE-RESPALDO-INTEGRIDAD", "El paquete de archivos digitales contiene rutas inválidas.");
                }
            }

            return null;
        }
        catch (InvalidDataException)
        {
            return Error.Tecnico("E-OPE-RESPALDO-INTEGRIDAD", "El paquete de archivos digitales del respaldo está dañado.");
        }
    }

    private bool PrepararYReemplazarArchivosDigitales(string rutaZipOrigen, string carpetaTmp, string carpetaBak)
    {
        if (!File.Exists(rutaZipOrigen))
        {
            return false;
        }

        Directory.CreateDirectory(carpetaTmp);
        var prefijoTmp = Path.GetFullPath(carpetaTmp) + Path.DirectorySeparatorChar;
        using (var zip = ZipFile.OpenRead(rutaZipOrigen))
        {
            foreach (var entrada in zip.Entries)
            {
                var destinoArchivo = Path.GetFullPath(Path.Combine(carpetaTmp, entrada.FullName));
                if (!destinoArchivo.StartsWith(prefijoTmp, StringComparison.OrdinalIgnoreCase))
                {
                    throw new IOException("Ruta inválida en paquete de archivos digitales.");
                }

                if (string.IsNullOrEmpty(entrada.Name))
                {
                    Directory.CreateDirectory(destinoArchivo);
                    continue;
                }

                var dirPadre = Path.GetDirectoryName(destinoArchivo);
                if (!string.IsNullOrEmpty(dirPadre))
                {
                    Directory.CreateDirectory(dirPadre);
                }

                entrada.ExtractToFile(destinoArchivo, overwrite: true);
            }
        }

        IntentarEliminarDirectorio(carpetaBak);
        if (Directory.Exists(_directorioArchivos))
        {
            Directory.Move(_directorioArchivos, carpetaBak);
        }

        var dirPadreDestino = Path.GetDirectoryName(_directorioArchivos);
        if (!string.IsNullOrEmpty(dirPadreDestino))
        {
            Directory.CreateDirectory(dirPadreDestino);
        }

        Directory.Move(carpetaTmp, _directorioArchivos);
        return true;
    }

    private void RevertirArchivosDigitales(string carpetaBak)
    {
        IntentarEliminarDirectorio(_directorioArchivos);
        if (Directory.Exists(carpetaBak))
        {
            Directory.Move(carpetaBak, _directorioArchivos);
        }
    }

    private static void IntentarEliminarDirectorio(string carpeta)
    {
        try
        {
            if (Directory.Exists(carpeta))
            {
                Directory.Delete(carpeta, recursive: true);
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // Limpieza auxiliar de temporales.
        }
    }

    private void RegistrarUltimoRespaldo(MetadatoRespaldoRpo metadato)
    {
        lock (_sincronizacion)
        {
            _ultimoRespaldo = metadato;
            try
            {
                var carpeta = Path.GetDirectoryName(RutaMetadatoRpo);
                if (!string.IsNullOrEmpty(carpeta))
                {
                    Directory.CreateDirectory(carpeta);
                }

                File.WriteAllText(RutaMetadatoRpo, JsonSerializer.Serialize(metadato, OpcionesJsonMetadato), Encoding.UTF8);
            }
            catch (IOException)
            {
                // El registro en memoria sigue disponible para la ventana RPO actual.
            }
        }
    }

    private MetadatoRespaldoRpo? LeerMetadatoDisco()
    {
        try
        {
            if (!File.Exists(RutaMetadatoRpo))
            {
                return null;
            }

            return JsonSerializer.Deserialize<MetadatoRespaldoRpo>(File.ReadAllText(RutaMetadatoRpo, Encoding.UTF8));
        }
        catch (Exception error) when (error is IOException or JsonException)
        {
            return null;
        }
    }

    private sealed record MetadatoRespaldoRpo(string Ruta, string HuellaSha256, DateTimeOffset GeneradoEnUtc);
}
