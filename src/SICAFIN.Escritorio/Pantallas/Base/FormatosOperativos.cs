using System.Buffers;
using System.Collections.Frozen;
using System.Globalization;
using System.Security.Cryptography;
using Google.Protobuf;
using SICAFIN.Contratos.Credito;
using SICAFIN.Contratos.Socios;
using SICAFIN.Escritorio.Presentacion.Formatos;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Archivo digital validado con huella SHA-256 en memoria lista para envío gRPC.</summary>
internal sealed record ArchivoDigitalCargado(string Nombre, ByteString Contenido, string HuellaSha256, long TamanoBytes);

/// <summary>Resultado tipado al leer un archivo digital desde disco o stream.</summary>
internal sealed record ResultadoLecturaArchivo(ArchivoDigitalCargado? Archivo, string? ErrorMensaje);

/// <summary>Utilidades compartidas de formato monetario, UUID y archivos digitales en pantallas operativas.</summary>
internal static class FormatosOperativos
{
    public static bool TryParseCentavos(string? texto, out long centavos, bool permitirCero = false)
    {
        centavos = 0;
        if (!ParseadorMontos.IntentarConvertirDolaresACentavos(texto, out centavos, maximoDecimales: 2))
        {
            return false;
        }

        return permitirCero ? centavos >= 0 : centavos > 0;
    }

    internal enum EstiloReferencia
    {
        PrefijoOriginal,
        PrefijoCompacto,
        UuidMayusculas,
        UuidMinusculas,
        CompactaConElipsis,
        UuidMayusculasSinPrefijo,
        UuidUltimosDoceMayusculas,
        IdentificadorCorto,
    }

    internal static string ReferenciaCortaUuid(string? id) =>
        FormatearReferencia(id, EstiloReferencia.UuidUltimosDoceMayusculas);

    internal static string FormatearReferencia(string? identificador, EstiloReferencia estilo = EstiloReferencia.PrefijoOriginal)
    {
        if (estilo == EstiloReferencia.UuidUltimosDoceMayusculas)
        {
            return Guid.TryParse(identificador, out var uuidCorto)
                ? uuidCorto.ToString("N")[^12..].ToUpperInvariant()
                : "—";
        }

        if (estilo == EstiloReferencia.IdentificadorCorto)
        {
            var limpio = identificador?.Trim();
            return string.IsNullOrEmpty(limpio) ? string.Empty : limpio[..Math.Min(8, limpio.Length)];
        }

        if (estilo is EstiloReferencia.UuidMayusculas or EstiloReferencia.UuidMinusculas or EstiloReferencia.UuidMayusculasSinPrefijo)
        {
            if (!Guid.TryParse(identificador, out var uuid))
            {
                return estilo switch
                {
                    EstiloReferencia.UuidMinusculas => "Referencia no disponible",
                    EstiloReferencia.UuidMayusculasSinPrefijo => "no disponible",
                    _ => "Sin referencia",
                };
            }

            var inicio = uuid.ToString("N")[..8];
            return estilo switch
            {
                EstiloReferencia.UuidMinusculas => $"Ref. {inicio}",
                EstiloReferencia.UuidMayusculasSinPrefijo => inicio.ToUpperInvariant(),
                _ => $"Ref. {inicio.ToUpperInvariant()}",
            };
        }

        if (string.IsNullOrWhiteSpace(identificador))
        {
            return estilo == EstiloReferencia.CompactaConElipsis ? string.Empty : "Sin referencia";
        }

        var valor = estilo == EstiloReferencia.PrefijoOriginal
            ? identificador
            : identificador.Replace("-", string.Empty, StringComparison.Ordinal).Trim();
        var referencia = valor[..Math.Min(8, valor.Length)];
        return estilo switch
        {
            EstiloReferencia.CompactaConElipsis => valor.Length > 8 ? $"{referencia.ToUpperInvariant()}…" : referencia,
            EstiloReferencia.PrefijoCompacto => $"Ref. {referencia.ToUpperInvariant()}",
            _ => $"Ref. {referencia}",
        };
    }

    private static readonly FrozenDictionary<string, string> SiglasOperativas =
        new[] { "SEPS", "UAFE", "JPRF", "ROII", "ROS", "RESU", "LOPDP", "SFPS", "PEP", "PDF", "XML", "CSV" }
            .ToFrozenDictionary(sigla => sigla, StringComparer.OrdinalIgnoreCase);

    internal static string HumanizarCodigo(string? codigo)
    {
        if (string.IsNullOrWhiteSpace(codigo))
        {
            return string.Empty;
        }

        var palabras = codigo.Split(['_', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        for (var indice = 0; indice < palabras.Length; indice++)
        {
            var palabra = palabras[indice];
            if (SiglasOperativas.TryGetValue(palabra, out var sigla))
            {
                palabras[indice] = sigla;
                continue;
            }

            var minuscula = palabra.ToLowerInvariant();
            palabras[indice] = indice == 0
                ? char.ToUpperInvariant(minuscula[0]) + minuscula[1..]
                : minuscula;
        }

        return string.Join(' ', palabras);
    }

    public static string FormatearDolares(long centavos) =>
        $"$ {(centavos / 100m).ToString("N2", CultureInfo.InvariantCulture)}";

    public static bool TryParsePorcentajeMillonesimas(string? texto, out long millonesimas, bool permitirCero = false)
    {
        millonesimas = 0;
        if (!ParseadorMontos.IntentarConvertirExacto(
            texto, 10_000, out millonesimas, maximoUnidades: 1_000_000, maximoDecimales: 4))
        {
            return false;
        }

        return permitirCero ? millonesimas >= 0 : millonesimas > 0;
    }

    public static string FormatearPorcentaje(long millonesimas) =>
        $"{(millonesimas / 10_000m).ToString("0.00", CultureInfo.InvariantCulture)} %";

    public static bool TryParseEntero(string? texto, int minimo, int maximo, out int valor)
    {
        valor = 0;
        var limpio = texto?.Trim();
        if (limpio is not { Length: > 0 }
            || !int.TryParse(limpio, NumberStyles.Integer, CultureInfo.InvariantCulture, out valor))
        {
            return false;
        }

        return valor >= minimo && valor <= maximo;
    }

    public static bool TryParseUuid(string? texto, out Guid valor)
    {
        if (Guid.TryParseExact(texto?.Trim(), "D", out var parsed) && parsed != Guid.Empty)
        {
            valor = parsed;
            return true;
        }

        valor = Guid.Empty;
        return false;
    }

    public static bool TryParseUuidOpcional(string? texto, out string normalizado)
    {
        var limpio = texto?.Trim() ?? string.Empty;
        if (limpio.Length == 0)
        {
            normalizado = string.Empty;
            return true;
        }

        if (TryParseUuid(limpio, out var uuid))
        {
            normalizado = uuid.ToString("D");
            return true;
        }

        normalizado = string.Empty;
        return false;
    }

    public static bool TryParseFechaIso(string? texto, out string normalizada)
    {
        if (DateOnly.TryParseExact(texto?.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var fecha))
        {
            normalizada = fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            return true;
        }

        normalizada = string.Empty;
        return false;
    }

    public static bool TryParseFechaIsoOpcional(string? texto, out string normalizada)
    {
        var limpio = texto?.Trim() ?? string.Empty;
        if (limpio.Length == 0)
        {
            normalizada = string.Empty;
            return true;
        }

        return TryParseFechaIso(limpio, out normalizada);
    }

    public static async Task<ResultadoLecturaArchivo> LeerArchivoDigitalAsync(
        string nombre,
        Stream contenido,
        long limiteBytes,
        CancellationToken ct)
    {
        var nombreSeguro = nombre.Trim();
        if (nombreSeguro.Length is 0 or > 200 || nombreSeguro.Contains('/') || nombreSeguro.Contains('\\')
            || nombreSeguro.Contains("..", StringComparison.Ordinal) || nombreSeguro.Any(char.IsControl))
        {
            return new ResultadoLecturaArchivo(null, "El nombre del archivo no puede contener rutas ni superar 200 caracteres.");
        }

        using var memoria = new MemoryStream();
        var buffer = ArrayPool<byte>.Shared.Rent(64 * 1024);
        try
        {
            int leidos;
            while ((leidos = await contenido.ReadAsync(buffer.AsMemory(), ct)) > 0)
            {
                if (ct.IsCancellationRequested)
                {
                    return new ResultadoLecturaArchivo(null, null);
                }

                if (memoria.Length + leidos > limiteBytes)
                {
                    var mib = Math.Max(1, limiteBytes / (1024 * 1024));
                    return new ResultadoLecturaArchivo(null, $"El archivo supera el límite de {mib} MiB.");
                }

                memoria.Write(buffer, 0, leidos);
            }

            if (ct.IsCancellationRequested)
            {
                return new ResultadoLecturaArchivo(null, null);
            }

            if (memoria.Length == 0)
            {
                return new ResultadoLecturaArchivo(null, "El archivo adjunto no puede estar vacío.");
            }

            var bytes = ByteString.CopyFrom(memoria.GetBuffer(), 0, (int)memoria.Length);
            var huella = Convert.ToHexStringLower(SHA256.HashData(bytes.Span));
            return new ResultadoLecturaArchivo(new ArchivoDigitalCargado(nombreSeguro, bytes, huella, bytes.Length), null);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(memoria.GetBuffer().AsSpan(0, (int)memoria.Length));
            ArrayPool<byte>.Shared.Return(buffer, clearArray: true);
        }
    }

    public static ArchivoRespaldoSolicitud CrearArchivoRespaldo(
        ArchivoDigitalCargado archivo,
        string tipoDocumental,
        string clasificacion,
        string politicaRetencionId,
        string? conservarHasta = null) =>
        new()
        {
            Nombre = archivo.Nombre,
            TipoDocumental = tipoDocumental,
            Clasificacion = clasificacion,
            Huella = archivo.HuellaSha256,
            TamanoBytes = archivo.TamanoBytes,
            PoliticaRetencionId = politicaRetencionId,
            ConservarHasta = conservarHasta ?? string.Empty,
            Contenido = archivo.Contenido,
        };

    public static ArchivoDocumentoCreditoContrato CrearArchivoDocumentoCredito(
        ArchivoDigitalCargado archivo,
        ClasificacionDocumentoCreditoContrato clasificacion,
        string politicaRetencionId,
        string? conservarHasta = null) =>
        new()
        {
            NombreArchivo = archivo.Nombre,
            Clasificacion = clasificacion,
            Contenido = archivo.Contenido,
            PoliticaRetencionId = politicaRetencionId,
            HuellaSha256Esperada = archivo.HuellaSha256,
            TamanoBytesDeclarado = archivo.TamanoBytes,
            ConservarHasta = conservarHasta ?? string.Empty,
        };

    public static bool TryParseUtcIso(string? texto, bool opcional, out string normalizado)
    {
        normalizado = string.Empty;
        var limpio = texto?.Trim();
        if (limpio is not { Length: > 0 })
        {
            return opcional;
        }

        if (!DateTimeOffset.TryParse(
            limpio,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out var fecha))
        {
            return false;
        }

        normalizado = fecha.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
        return true;
    }

    public static bool TryParseEnteroLargo(string? texto, long minimo, long maximo, out long valor)
    {
        valor = 0;
        var limpio = texto?.Trim();
        if (limpio is not { Length: > 0 }
            || !long.TryParse(limpio, NumberStyles.Integer, CultureInfo.InvariantCulture, out valor))
        {
            return false;
        }

        return valor >= minimo && valor <= maximo;
    }

    public static bool TryParseUuidLista(string? texto, bool opcional, out List<string> uuids)
    {
        uuids = [];
        if (string.IsNullOrWhiteSpace(texto))
        {
            return opcional;
        }

        var partes = texto.Split([',', ';', '\r', '\n', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var vistos = new HashSet<string>(StringComparer.Ordinal);
        foreach (var parte in partes)
        {
            if (!TryParseUuid(parte, out var uuid))
            {
                uuids.Clear();
                return false;
            }

            var normalizado = uuid.ToString("D");
            if (vistos.Add(normalizado))
            {
                uuids.Add(normalizado);
            }
        }

        return uuids.Count > 0 || opcional;
    }
}
