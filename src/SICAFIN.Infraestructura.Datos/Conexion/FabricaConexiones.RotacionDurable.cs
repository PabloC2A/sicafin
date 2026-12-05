using System.Runtime.Versioning;
using System.Security;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Data.Sqlite;

namespace SICAFIN.Infraestructura.Datos.Conexion;

/// <summary>Puntos de interrupción sintéticos para las pruebas de recuperación durable.</summary>
internal enum PuntoRotacionDurable
{
    IntencionPublicada,
    BaseRekeyeada,
}

public sealed partial class FabricaConexiones
{
    private const int VersionIntencionRotacion = 1;
    private const string SufijoIntencionRotacion = ".sicafin.rotacion-pendiente.dpapi";

    /// <summary>
    /// Reconcilia una intención de rotación pendiente. Sin marcador devuelve exactamente las opciones
    /// recibidas y no crea archivos; ante cualquier ambigüedad conserva marcador y datos sin cambios.
    /// </summary>
    public static OpcionesConexion RecuperarRotacionPendiente(OpcionesConexion opciones, string? rutaConfiguracionJson)
    {
        ArgumentNullException.ThrowIfNull(opciones);
        ArgumentException.ThrowIfNullOrWhiteSpace(opciones.RutaBase);

        var rutaBase = Path.GetFullPath(opciones.RutaBase);
        var rutaIntencion = RutaIntencionRotacion(rutaBase);
        if (!IntentoLeerArchivo(rutaIntencion, out _))
        {
            return opciones;
        }

        if (string.IsNullOrWhiteSpace(rutaConfiguracionJson))
        {
            throw new ErrorConexion("Hay una rotación pendiente sin una ruta JSON efectiva; no se modificó la base ni la configuración.");
        }

        if (!OperatingSystem.IsWindows())
        {
            throw new ErrorConexion("La rotación pendiente requiere DPAPI en Windows; no se modificó la base ni la configuración.");
        }

        var rutaConfig = Path.GetFullPath(rutaConfiguracionJson);
        var fabrica = new FabricaConexiones(opciones, () => null);
        using var exclusion = fabrica.AdquirirExclusionMantenimiento();

        if (!IntentoLeerArchivo(rutaIntencion, out var protegida))
        {
            return opciones;
        }

        var intencion = DesprotegerIntencion(protegida);
        ValidarIntencion(intencion, rutaBase, rutaConfig);

        var candidatos = new[] { intencion.ClaveAnterior, intencion.ClaveNueva };
        var clavesValidas = new List<string>(capacity: 1);
        foreach (var clave in candidatos)
        {
            if (ProbarClaveIntegraSoloLectura(rutaBase, clave))
            {
                clavesValidas.Add(clave);
            }
        }

        if (clavesValidas.Count != 1)
        {
            throw new ErrorConexion("La rotación pendiente no tiene exactamente una clave íntegra; no se modificó la base ni la configuración.");
        }

        var claveEfectiva = clavesValidas[0];
        var snapshotConfiguracion = File.ReadAllBytes(rutaConfig);
        var raiz = LeerConfiguracion(rutaConfig);
        var estadoConfig = LeerEstadoConfiguracion(raiz, rutaBase);
        if (!candidatos.Contains(estadoConfig.ClaveEfectiva, StringComparer.Ordinal))
        {
            throw new ErrorConexion("La clave efectiva del JSON no coincide con las candidatas de la rotación; no se modificó la base ni la configuración.");
        }

        var claveProtegida = estadoConfig.ClavePersistida;
        if (!string.Equals(estadoConfig.ClaveEfectiva, claveEfectiva, StringComparison.Ordinal)
            || estadoConfig.Proteccion != ProteccionClave.Dpapi)
        {
            claveProtegida = ProtegerClave(claveEfectiva);
            EscribirConfiguracionAtomica(raiz, estadoConfig, claveProtegida, rutaConfig, snapshotConfiguracion);

            var configuracionPersistida = LeerConfiguracion(rutaConfig);
            var estadoPersistido = LeerEstadoConfiguracion(configuracionPersistida, rutaBase);
            if (estadoPersistido.Proteccion != ProteccionClave.Dpapi
                || !string.Equals(estadoPersistido.ClaveEfectiva, claveEfectiva, StringComparison.Ordinal))
            {
                throw new ErrorConexion("La configuración recuperada no confirmó la clave válida; se conserva la intención pendiente.");
            }

            claveProtegida = estadoPersistido.ClavePersistida;
        }

        try
        {
            File.Delete(rutaIntencion);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or SecurityException)
        {
            throw new ErrorConexion("La recuperación validó la clave pero no pudo retirar el marcador; el arranque permanece detenido.", error);
        }

        if (string.Equals(estadoConfig.ClaveEfectiva, claveEfectiva, StringComparison.Ordinal)
            && estadoConfig.Proteccion == opciones.Proteccion
            && string.Equals(opciones.ClaveBase, claveProtegida, StringComparison.Ordinal))
        {
            return opciones;
        }

        return new OpcionesConexion
        {
            RutaBase = opciones.RutaBase,
            ClaveBase = claveProtegida,
            Proteccion = ProteccionClave.Dpapi,
            VersionEsquemaEsperada = opciones.VersionEsquemaEsperada,
            SinCifradoParaPruebas = opciones.SinCifradoParaPruebas,
        };
    }

    [SupportedOSPlatform("windows")]
    private OpcionesConexion RotarClaveDirectamenteConIntencion(string claveNueva, string rutaRespaldoVerificado)
    {
        using var exclusion = AdquirirExclusionMantenimiento();
        ExigirSinIntencionRotacion(_opciones.RutaBase);

        var claveActual = ClaveEnClaro();
        if (string.Equals(claveActual, claveNueva, StringComparison.Ordinal))
        {
            throw new ErrorConexion("La clave nueva debe ser distinta de la clave actual; no se publicó la intención de rotación.");
        }

        VerificarRespaldo(rutaRespaldoVerificado, claveActual);
        CrearIntencionRotacion(_opciones.RutaBase, claveActual, claveNueva, rutaConfiguracionJson: null);
        _opciones.InyectarFallaRotacionDurable?.Invoke(PuntoRotacionDurable.IntencionPublicada);

        var nuevas = AplicarRekeyVerificado(claveActual, claveNueva, exclusion);
        _opciones.InyectarFallaRotacionDurable?.Invoke(PuntoRotacionDurable.BaseRekeyeada);
        EliminarIntencionRotacion(_opciones.RutaBase);
        return nuevas;
    }

    [SupportedOSPlatform("windows")]
    private OpcionesConexion RotarClavePersistiendoConfiguracion(
        string claveNueva,
        string rutaRespaldoVerificado,
        string rutaConfiguracionJson)
    {
        var rutaConfig = Path.GetFullPath(rutaConfiguracionJson);
        using var exclusion = AdquirirExclusionMantenimiento();
        ExigirSinIntencionRotacion(_opciones.RutaBase);

        var claveActual = ClaveEnClaro();
        if (string.Equals(claveActual, claveNueva, StringComparison.Ordinal))
        {
            throw new ErrorConexion("La clave nueva debe ser distinta de la clave actual; no se publicó la intención de rotación.");
        }

        var snapshotConfiguracion = File.ReadAllBytes(rutaConfig);
        var raiz = LeerConfiguracion(rutaConfig);
        var estadoActual = LeerEstadoConfiguracion(raiz, Path.GetFullPath(_opciones.RutaBase));
        if (!string.Equals(estadoActual.ClaveEfectiva, claveActual, StringComparison.Ordinal))
        {
            throw new ErrorConexion("La clave efectiva del JSON no coincide con la fábrica; no se inició la rotación.");
        }

        VerificarRespaldo(rutaRespaldoVerificado, claveActual);
        var claveProtegida = ProtegerClave(claveNueva);
        estadoActual.Datos[estadoActual.NombreClave] = claveProtegida;
        if (estadoActual.NombreProteccion is null)
        {
            estadoActual.Datos["Proteccion"] = nameof(ProteccionClave.Dpapi);
        }
        else
        {
            estadoActual.Datos[estadoActual.NombreProteccion] = nameof(ProteccionClave.Dpapi);
        }

        var jsonActualizado = raiz.ToJsonString(OpcionesJsonConfiguracion);
        var rutaTemporal = Path.Combine(
            Path.GetDirectoryName(rutaConfig)!,
            $".{Path.GetFileName(rutaConfig)}.{Guid.CreateVersion7():N}.tmp");
        var rutaBak = rutaConfig + ".bak";
        var rutaIntencion = RutaIntencionRotacion(_opciones.RutaBase);
        var reemplazoEjecutado = false;
        var baseRekeyeada = false;

        CrearIntencionRotacion(_opciones.RutaBase, claveActual, claveNueva, rutaConfig);
        _opciones.InyectarFallaRotacionDurable?.Invoke(PuntoRotacionDurable.IntencionPublicada);
        try
        {
            AplicarRekeyVerificado(claveActual, claveNueva, exclusion);
            baseRekeyeada = true;
            _opciones.InyectarFallaRotacionDurable?.Invoke(PuntoRotacionDurable.BaseRekeyeada);

            using (var flujo = new FileStream(rutaTemporal, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
            {
                var bytes = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(jsonActualizado);
                flujo.Write(bytes);
                flujo.Flush(flushToDisk: true);
            }

            ExigirSnapshotConfiguracion(rutaConfig, snapshotConfiguracion);
            File.Replace(rutaTemporal, rutaConfig, rutaBak, ignoreMetadataErrors: true);
            reemplazoEjecutado = true;

            var guardada = LeerEstadoConfiguracion(LeerConfiguracion(rutaConfig), Path.GetFullPath(_opciones.RutaBase));
            if (guardada.Proteccion != ProteccionClave.Dpapi
                || !string.Equals(guardada.ClaveEfectiva, claveNueva, StringComparison.Ordinal))
            {
                throw new IOException("La verificación posterior del archivo JSON no coincide con la nueva clave.");
            }

            EliminarIntencionRotacion(_opciones.RutaBase);
            return new OpcionesConexion
            {
                RutaBase = _opciones.RutaBase,
                ClaveBase = guardada.ClavePersistida,
                Proteccion = ProteccionClave.Dpapi,
                VersionEsquemaEsperada = _opciones.VersionEsquemaEsperada,
            };
        }
        catch (ErrorConexion)
        {
            IntentarEliminarArchivo(rutaTemporal);
            throw;
        }

        catch (Exception error) when (error is IOException or UnauthorizedAccessException or SecurityException or JsonException)
        {
            IntentarEliminarArchivo(rutaTemporal);
            var configuracionRevertida = !reemplazoEjecutado;
            if (reemplazoEjecutado)
            {
                try
                {
                    File.Replace(rutaBak, rutaConfig, destinationBackupFileName: null, ignoreMetadataErrors: true);
                    var restaurada = LeerEstadoConfiguracion(LeerConfiguracion(rutaConfig), Path.GetFullPath(_opciones.RutaBase));
                    configuracionRevertida = string.Equals(restaurada.ClaveEfectiva, claveActual, StringComparison.Ordinal);
                }
                catch (Exception errorCopia) when (errorCopia is IOException or UnauthorizedAccessException or JsonException or ErrorConexion)
                {
                    configuracionRevertida = false;
                }
            }

            try
            {
                if (baseRekeyeada)
                {
                    var opcionesClaveNueva = new OpcionesConexion
                    {
                        RutaBase = _opciones.RutaBase,
                        ClaveBase = claveNueva,
                        Proteccion = ProteccionClave.Ninguna,
                        VersionEsquemaEsperada = _opciones.VersionEsquemaEsperada,
                    };
                    new FabricaConexiones(opcionesClaveNueva, _sesionActual)
                        .AplicarRekeyVerificado(claveNueva, claveActual, exclusion);
                }

                if (configuracionRevertida)
                {
                    EliminarIntencionRotacion(_opciones.RutaBase);
                }
            }
            catch (Exception errorReversion)
            {
                throw new ErrorConexion(
                    "Falló la persistencia de la configuración y tampoco se pudo completar la reversión; se conserva la intención de rotación.",
                    new AggregateException(error, errorReversion));
            }

            if (!configuracionRevertida)
            {
                throw new ErrorConexion("No se pudo restaurar la configuración anterior; se conserva la intención de rotación.", error);
            }

            throw new ErrorConexion("No se pudo persistir la nueva clave en la configuración; se revirtió la rotación.", error);
        }
    }

    [SupportedOSPlatform("windows")]
    private static void ExigirSinIntencionRotacion(string rutaBase)
    {
        if (IntentoLeerArchivo(RutaIntencionRotacion(rutaBase), out _))
        {
            throw new ErrorConexion("Ya existe una intención de rotación pendiente; no se inicia otra rotación.");
        }
    }

    [SupportedOSPlatform("windows")]
    private static void CrearIntencionRotacion(string rutaBase, string claveAnterior, string claveNueva, string? rutaConfiguracionJson)
    {
        var rutaCanonica = Path.GetFullPath(rutaBase);
        if (string.Equals(claveAnterior, claveNueva, StringComparison.Ordinal))
        {
            throw new ErrorConexion("La clave nueva debe ser distinta de la clave actual; no se publicó la intención de rotación.");
        }

        var rutaMarcador = RutaIntencionRotacion(rutaCanonica);
        ExigirSinIntencionRotacion(rutaCanonica);
        var intencion = new IntencionRotacion(
            VersionIntencionRotacion,
            rutaCanonica,
            claveAnterior,
            claveNueva,
            rutaConfiguracionJson is null ? null : Path.GetFullPath(rutaConfiguracionJson));
        var bytes = JsonSerializer.SerializeToUtf8Bytes(intencion);
        var protegida = ProtectedData.Protect(bytes, null, DataProtectionScope.CurrentUser);
        var temporal = rutaMarcador + $".{Guid.CreateVersion7():N}.tmp";
        try
        {
            using (var flujo = new FileStream(temporal, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
            {
                flujo.Write(protegida);
                flujo.Flush(flushToDisk: true);
            }

            File.Move(temporal, rutaMarcador);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or SecurityException)
        {
            IntentarEliminarArchivo(temporal);
            throw new ErrorConexion("No se pudo publicar de forma durable la intención de rotación; no se cambió la clave.", error);
        }
    }

    [SupportedOSPlatform("windows")]
    private static void EliminarIntencionRotacion(string rutaBase)
    {
        try
        {
            File.Delete(RutaIntencionRotacion(rutaBase));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or SecurityException)
        {
            throw new ErrorConexion("No se pudo retirar la intención durable de rotación; se conserva para recuperación.", error);
        }
    }

    private static string RutaIntencionRotacion(string rutaBase) => Path.GetFullPath(rutaBase) + SufijoIntencionRotacion;

    private static bool IntentoLeerArchivo(string ruta, out byte[] contenido)
    {
        try
        {
            using var flujo = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.Read);
            using var memoria = new MemoryStream();
            flujo.CopyTo(memoria);
            contenido = memoria.ToArray();
            return true;
        }
        catch (FileNotFoundException)
        {
            contenido = [];
            return false;
        }
        catch (DirectoryNotFoundException)
        {
            contenido = [];
            return false;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or SecurityException)
        {
            throw new ErrorConexion("No se pudo determinar la presencia o leer el marcador de rotación; el arranque permanece detenido.", error);
        }
    }

    [SupportedOSPlatform("windows")]
    private static IntencionRotacion DesprotegerIntencion(byte[] protegida)
    {
        try
        {
            var json = ProtectedData.Unprotect(protegida, null, DataProtectionScope.CurrentUser);
            return JsonSerializer.Deserialize<IntencionRotacion>(json)
                ?? throw new ErrorConexion("El marcador de rotación no contiene metadatos válidos.");
        }
        catch (Exception error) when (error is CryptographicException or JsonException or NotSupportedException)
        {
            throw new ErrorConexion("El marcador de rotación no se pudo autenticar o su formato no es válido.", error);
        }
    }

    private static void ValidarIntencion(IntencionRotacion intencion, string rutaBase, string rutaConfig)
    {
        if (intencion.Version != VersionIntencionRotacion
            || string.IsNullOrWhiteSpace(intencion.RutaBase)
            || string.IsNullOrWhiteSpace(intencion.ClaveAnterior)
            || string.IsNullOrWhiteSpace(intencion.ClaveNueva)
            || string.Equals(intencion.ClaveAnterior, intencion.ClaveNueva, StringComparison.Ordinal)
            || string.IsNullOrWhiteSpace(intencion.RutaConfiguracionJson))
        {
            throw new ErrorConexion("El marcador no contiene una versión, ruta o clave efectiva válida; no se modificó la base ni la configuración.");
        }

        var comparacion = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (!string.Equals(Path.GetFullPath(intencion.RutaBase), rutaBase, comparacion)
            || !string.Equals(Path.GetFullPath(intencion.RutaConfiguracionJson), rutaConfig, comparacion))
        {
            throw new ErrorConexion("El marcador de rotación no corresponde a las rutas efectivas; no se modificó la base ni la configuración.");
        }
    }

    private static bool ProbarClaveIntegraSoloLectura(string rutaBase, string clave)
    {
        if (VerificacionArranque.CabeceraEsTextoPlano(rutaBase))
        {
            throw new ErrorConexion("La base no conserva una cabecera cifrada; no se modificó la base ni la configuración.");
        }

        var cadenaBase = new SqliteConnectionStringBuilder(CadenaConexion(rutaBase, clave));
        var dataSource = cadenaBase.DataSource;
        var separador = dataSource.IndexOf('?', StringComparison.Ordinal);
        if (separador < 0)
        {
            throw new ErrorConexion("La conexión cifrada no generó una ruta SQLite URI válida.");
        }

        cadenaBase.Mode = SqliteOpenMode.ReadOnly;
        cadenaBase.DataSource = dataSource[..(separador + 1)] + "cipher=sqlcipher&legacy=4&immutable=1";
        var cadena = cadenaBase.ToString();
        using var conexion = new SqliteConnection(cadena);
        using var comando = conexion.CreateCommand();
        try
        {
            conexion.Open();
            comando.CommandText = "SELECT count(*) FROM sqlite_schema;";
            comando.ExecuteScalar();
        }
        catch (SqliteException error) when (error.SqliteErrorCode == 26)
        {
            return false;
        }
        catch (SqliteException error)
        {
            throw new ErrorConexion($"No se pudo abrir o leer sqlite_schema en modo solo lectura (SQLite Error {error.SqliteErrorCode}); no se modificó la base ni la configuración.", error);
        }

        string? resultado;
        try
        {
            comando.CommandText = "PRAGMA integrity_check;";
            resultado = comando.ExecuteScalar() as string;
        }
        catch (SqliteException error)
        {
            throw new ErrorConexion($"PRAGMA integrity_check falló después de abrir sqlite_schema (SQLite Error {error.SqliteErrorCode}); no se modificó la base ni la configuración.", error);
        }

        if (!string.Equals(resultado, "ok", StringComparison.OrdinalIgnoreCase))
        {
            throw new ErrorConexion("La clave abre una base que no supera PRAGMA integrity_check; no se modificó la base ni la configuración.");
        }

        return true;
    }

    private static JsonObject LeerConfiguracion(string ruta)
    {
        try
        {
            var texto = File.ReadAllText(ruta, Encoding.UTF8);
            return JsonNode.Parse(texto) as JsonObject
                ?? throw new ErrorConexion("La configuración JSON no tiene un objeto raíz válido; no se modificó la base ni la configuración.");
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            throw new ErrorConexion("No se pudo leer o validar la configuración JSON; no se modificó la base ni la configuración.", error);
        }
    }

    [SupportedOSPlatform("windows")]
    private static EstadoConfiguracionJson LeerEstadoConfiguracion(JsonObject raiz, string rutaBase)
    {
        var nombreDatos = NombrePropiedadUnica(raiz, "Datos")
            ?? throw new ErrorConexion("La configuración no tiene una sección Datos única; no se modificó la base ni la configuración.");
        if (raiz[nombreDatos] is not JsonObject datos)
        {
            throw new ErrorConexion("La sección Datos no es un objeto JSON; no se modificó la base ni la configuración.");
        }

        var nombreRuta = NombrePropiedadUnica(datos, "RutaBase")
            ?? throw new ErrorConexion("La configuración no tiene una RutaBase efectiva; no se modificó la base ni la configuración.");
        var rutaPersistida = ValorTexto(datos[nombreRuta], "RutaBase");
        var comparacion = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (!string.Equals(Path.GetFullPath(rutaPersistida), rutaBase, comparacion))
        {
            throw new ErrorConexion("La RutaBase del JSON no coincide con la base del marcador; no se modificó la base ni la configuración.");
        }

        var nombreClave = NombrePropiedadUnica(datos, "ClaveBase")
            ?? throw new ErrorConexion("La configuración no tiene una ClaveBase efectiva; no se modificó la base ni la configuración.");
        var clavePersistida = ValorTexto(datos[nombreClave], "ClaveBase");
        var nombreProteccion = NombrePropiedadUnica(datos, "Proteccion");
        var proteccionTexto = nombreProteccion is null ? nameof(ProteccionClave.Dpapi) : ValorTexto(datos[nombreProteccion], "Proteccion");
        if (!Enum.TryParse<ProteccionClave>(proteccionTexto, ignoreCase: true, out var proteccion)
            || !Enum.IsDefined(proteccion))
        {
            throw new ErrorConexion("La protección de ClaveBase no es compatible; no se modificó la base ni la configuración.");
        }

        var claveEfectiva = proteccion == ProteccionClave.Dpapi
            ? LeerClaveProtegida(clavePersistida)
            : clavePersistida;

        return new EstadoConfiguracionJson(datos, nombreClave, nombreProteccion, clavePersistida, proteccion, claveEfectiva);
    }

    [SupportedOSPlatform("windows")]
    private static string LeerClaveProtegida(string clave)
    {
        try
        {
            return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(clave), null, DataProtectionScope.CurrentUser));
        }
        catch (Exception error) when (error is FormatException or CryptographicException)
        {
            throw new ErrorConexion("La ClaveBase del JSON no se pudo descifrar con DPAPI CurrentUser; no se modificó la base ni la configuración.", error);
        }
    }

    private static void ExigirSnapshotConfiguracion(string ruta, byte[] snapshot)
    {
        var actual = File.ReadAllBytes(ruta);
        if (!actual.AsSpan().SequenceEqual(snapshot))
        {
            throw new ErrorConexion("La configuración cambió durante la operación; no se sobrescribió el archivo ajeno y se conserva la intención pendiente.");
        }
    }

    private static void EscribirConfiguracionAtomica(JsonObject raiz, EstadoConfiguracionJson estado, string claveProtegida, string ruta, byte[] snapshot)
    {
        estado.Datos[estado.NombreClave] = claveProtegida;
        if (estado.NombreProteccion is null)
        {
            estado.Datos["Proteccion"] = nameof(ProteccionClave.Dpapi);
        }
        else
        {
            estado.Datos[estado.NombreProteccion] = nameof(ProteccionClave.Dpapi);
        }

        var carpeta = Path.GetDirectoryName(ruta)
            ?? throw new ErrorConexion("No se pudo determinar el directorio de configuración; no se modificó la base ni la configuración.");
        var temporal = Path.Combine(carpeta, $".{Path.GetFileName(ruta)}.{Guid.CreateVersion7():N}.recovery.tmp");
        var respaldo = ruta + ".bak";
        try
        {
            using (var flujo = new FileStream(temporal, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
            {
                var json = JsonSerializer.SerializeToUtf8Bytes(raiz, OpcionesJsonConfiguracion);
                flujo.Write(json);
                flujo.Flush(flushToDisk: true);
            }

            ExigirSnapshotConfiguracion(ruta, snapshot);
            File.Replace(temporal, ruta, respaldo, ignoreMetadataErrors: true);
        }
        catch (ErrorConexion)
        {
            IntentarEliminarArchivo(temporal);
            throw;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or SecurityException or JsonException)
        {
            IntentarEliminarArchivo(temporal);
            throw new ErrorConexion("No se pudo guardar atómicamente la configuración recuperada; se conserva el marcador.", error);
        }
    }

    private static string? NombrePropiedadUnica(JsonObject objeto, string nombre)
    {
        var coincidencias = objeto.Select(elemento => elemento.Key)
            .Where(clave => string.Equals(clave, nombre, StringComparison.OrdinalIgnoreCase))
            .ToArray();
        if (coincidencias.Length > 1)
        {
            throw new ErrorConexion($"La configuración JSON repite la propiedad {nombre}; no se modificó la base ni la configuración.");
        }

        return coincidencias.SingleOrDefault();
    }

    private static string ValorTexto(JsonNode? valor, string nombre)
    {
        if (valor is JsonValue json && json.TryGetValue<string>(out var texto) && !string.IsNullOrWhiteSpace(texto))
        {
            return texto;
        }

        throw new ErrorConexion($"La propiedad {nombre} no contiene texto válido; no se modificó la base ni la configuración.");
    }

    private sealed record IntencionRotacion(int Version, string RutaBase, string ClaveAnterior, string ClaveNueva, string? RutaConfiguracionJson);

    private sealed record EstadoConfiguracionJson(
        JsonObject Datos,
        string NombreClave,
        string? NombreProteccion,
        string ClavePersistida,
        ProteccionClave Proteccion,
        string ClaveEfectiva);
}
