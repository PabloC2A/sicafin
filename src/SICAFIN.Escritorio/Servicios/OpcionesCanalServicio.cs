using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SICAFIN.Escritorio.Servicios;

internal sealed class ConfiguracionEscritorioDto
{
    public string? DireccionServidor { get; init; }

    public string? RutaCertificadoCaInterna { get; init; }

    public string? HuellaSpkiCaSha256 { get; init; }

    public int? LimiteMensajeBytes { get; init; }

    public int? MaximoIntentosEscritura { get; init; }
}

[JsonSourceGenerationOptions(
    PropertyNameCaseInsensitive = true,
    ReadCommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true)]
[JsonSerializable(typeof(ConfiguracionEscritorioDto))]
internal sealed partial class ContextoJsonEscritorio : JsonSerializerContext;

internal enum EstadoConexionServidor
{
    Responde,
    ErrorTls,
    RespuestaInesperada,
    LimiteSolicitudes,
    SinConfirmar,
}

/// <summary>Configuración del canal gRPC sobre TLS del escritorio.</summary>
public sealed class OpcionesCanalServicio
{
    /// <summary>Nombre del archivo JSON de configuración del canal del escritorio.</summary>
    public const string ArchivoConfiguracionPredeterminado = "escritorio.json";

    /// <summary>Variable de entorno opcional para señalar explícitamente el archivo <c>escritorio.json</c> (por ejemplo en desarrollo local).</summary>
    public const string VariableEntornoConfiguracion = "SICAFIN_ESCRITORIO_CONFIG";

    /// <summary>Dirección HTTPS del servicio en la red local (puerto 5443 por defecto).</summary>
    public string DireccionServidor { get; init; } = "https://localhost:5443";

    /// <summary>Huella SHA-256 en hexadecimal minúsculo del SPKI de la autoridad certificadora o del servidor.</summary>
    public string? HuellaSpkiCaSha256 { get; init; }

    /// <summary>Certificado raíz de la autoridad certificadora interna usado para validar la cadena TLS.</summary>
    public X509Certificate2? CertificadoCaInterna { get; init; }

    /// <summary>Ruta opcional al archivo de certificado de la autoridad certificadora interna (.cer/.crt/.pem).</summary>
    public string? RutaCertificadoCaInterna { get; init; }

    /// <summary>Límite máximo de recepción y envío de mensajes (&gt;= 32 MB).</summary>
    public int LimiteMensajeBytes { get; init; } = 32 * 1024 * 1024;

    /// <summary>Número máximo de intentos ante errores transitorios de transporte.</summary>
    public int MaximoIntentosEscritura { get; init; } = 3;

    /// <summary>Retraso base para el retroceso exponencial entre reintentos.</summary>
    public TimeSpan RetrasoBaseReintento { get; init; } = TimeSpan.FromMilliseconds(200);

    /// <summary>
    /// Resuelve la ruta del archivo <c>escritorio.json</c> separando binarios inmutables de configuración de máquina:
    /// 1) <paramref name="rutaArchivo"/> explícita;
    /// 2) variable de entorno <see cref="VariableEntornoConfiguracion"/> (Fail Fast si apunta a un archivo inexistente);
    /// 3) ruta de máquina <c>%ProgramData%\SICAFIN\configuracion\escritorio\escritorio.json</c>;
    /// 4) ruta portátil junto al ejecutable (<c>AppContext.BaseDirectory\escritorio.json</c>).
    /// Nunca busca en <c>%LOCALAPPDATA%</c> por defecto para impedir secuestro de confianza TLS por usuarios sin privilegios.
    /// </summary>
    internal static string ResolverRutaConfiguracion(
        string? rutaArchivo = null,
        Func<string, string?>? leerVariableEntorno = null,
        string? rutaProgramData = null,
        string? rutaBaseEjecutable = null)
    {
        if (!string.IsNullOrWhiteSpace(rutaArchivo))
        {
            return Path.GetFullPath(rutaArchivo.Trim());
        }

        var lectorEntorno = leerVariableEntorno ?? Environment.GetEnvironmentVariable;
        var desdeEntorno = lectorEntorno(VariableEntornoConfiguracion);
        if (!string.IsNullOrWhiteSpace(desdeEntorno))
        {
            return Path.GetFullPath(Environment.ExpandEnvironmentVariables(desdeEntorno.Trim()));
        }

        var baseProgramData = rutaProgramData ?? Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
        var rutaMaquina = string.IsNullOrWhiteSpace(baseProgramData)
            ? null
            : Path.Combine(baseProgramData, "SICAFIN", "configuracion", "escritorio", ArchivoConfiguracionPredeterminado);

        if (rutaMaquina is not null && File.Exists(rutaMaquina))
        {
            return rutaMaquina;
        }

        var baseEjecutable = string.IsNullOrWhiteSpace(rutaBaseEjecutable)
            ? AppContext.BaseDirectory
            : rutaBaseEjecutable;
        var rutaPortatil = Path.Combine(baseEjecutable, ArchivoConfiguracionPredeterminado);
        if (File.Exists(rutaPortatil))
        {
            return rutaPortatil;
        }

        return rutaMaquina ?? rutaPortatil;
    }

    /// <summary>
    /// Carga y valida la configuración del canal gRPC desde <paramref name="rutaArchivo"/>,
    /// <see cref="VariableEntornoConfiguracion"/>, <c>%ProgramData%\SICAFIN\configuracion\escritorio\escritorio.json</c>
    /// o junto al ejecutable, exigiendo URL HTTPS, certificado CA existente y huella SPKI SHA-256 de 64 hexadecimales.
    /// </summary>
    public static OpcionesCanalServicio CargarDesdeArchivo(string? rutaArchivo = null)
    {
        var ruta = ResolverRutaConfiguracion(rutaArchivo);

        if (!File.Exists(ruta))
        {
            throw new InvalidOperationException(
                $"No se encontró el archivo de configuración del escritorio '{ruta}'. " +
                "Configure 'escritorio.json' en '%ProgramData%\\SICAFIN\\configuracion\\escritorio\\escritorio.json' " +
                $"(o señale su ruta con {VariableEntornoConfiguracion} en desarrollo local) con DireccionServidor (https://...), " +
                "RutaCertificadoCaInterna y HuellaSpkiCaSha256.");
        }

        ConfiguracionEscritorioDto? dto;
        try
        {
            var contenido = File.ReadAllText(ruta);
            dto = JsonSerializer.Deserialize(contenido, ContextoJsonEscritorio.Default.ConfiguracionEscritorioDto);
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            throw new InvalidOperationException(
                $"El archivo de configuración '{ruta}' no tiene un formato JSON válido.",
                ex);
        }

        if (dto is null)
        {
            throw new InvalidOperationException($"El archivo de configuración '{ruta}' está vacío.");
        }

        if (string.IsNullOrWhiteSpace(dto.DireccionServidor)
            || !Uri.TryCreate(dto.DireccionServidor.Trim(), UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps)
        {
            throw new InvalidOperationException(
                $"La configuración DireccionServidor en '{ruta}' debe ser una URL HTTPS válida.");
        }

        if (string.IsNullOrWhiteSpace(dto.RutaCertificadoCaInterna))
        {
            throw new InvalidOperationException(
                $"Falta RutaCertificadoCaInterna en '{ruta}' para validar la cadena TLS contra la autoridad certificadora interna.");
        }

        var directorioBase = Path.GetDirectoryName(ruta) ?? AppContext.BaseDirectory;
        var rutaCa = Path.IsPathRooted(dto.RutaCertificadoCaInterna)
            ? dto.RutaCertificadoCaInterna
            : Path.GetFullPath(Path.Combine(directorioBase, dto.RutaCertificadoCaInterna));

        if (!File.Exists(rutaCa))
        {
            throw new InvalidOperationException(
                $"No se encontró el certificado de la autoridad certificadora interna configurado en RutaCertificadoCaInterna: '{rutaCa}'.");
        }

        var huella = dto.HuellaSpkiCaSha256?.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(huella) || huella.Length != 64 || !huella.All(Uri.IsHexDigit))
        {
            throw new InvalidOperationException(
                $"La configuración HuellaSpkiCaSha256 en '{ruta}' debe contener 64 caracteres hexadecimales SHA-256 de la clave pública de la autoridad certificadora.");
        }

        return new OpcionesCanalServicio
        {
            DireccionServidor = dto.DireccionServidor.Trim(),
            RutaCertificadoCaInterna = rutaCa,
            HuellaSpkiCaSha256 = huella,
            LimiteMensajeBytes = dto.LimiteMensajeBytes ?? 32 * 1024 * 1024,
            MaximoIntentosEscritura = dto.MaximoIntentosEscritura ?? 3,
        };
    }
}

/// <summary>Resultado de ejecutar un comando de escritura con tolerancia a fallos de red.</summary>
public enum EstadoComandoEscritura
{
    /// <summary>El comando se confirmó en el servidor (en el intento inicial, reintento o consulta posterior).</summary>
    Confirmado,

    /// <summary>El servidor rechazó el comando por regla de negocio o seguridad; no se reintenta.</summary>
    RechazadoFuncional,

    /// <summary>No fue posible confirmar si el comando se aplicó; la captura queda bloqueada hasta verificar.</summary>
    VerificacionPendiente,

    /// <summary>Error técnico definitivo (por ejemplo fallo de conexión o TLS antes de enviar el comando).</summary>
    ErrorTecnico,
}

/// <summary>Instantánea atómica del estado operativo visible de <see cref="CanalServicio"/>.</summary>
public readonly record struct EstadoCanalServicio(string? MensajeEstado, bool PuedeIniciarNuevaCaptura);

/// <summary>Resultado tipado de ejecutar o verificar un comando de escritura en <see cref="CanalServicio"/>.</summary>
public sealed record ResultadoComandoEscritura<T>(
    EstadoComandoEscritura Estado,
    T? Valor,
    string? CodigoError,
    string? Mensaje,
    int IntentosRealizados);
