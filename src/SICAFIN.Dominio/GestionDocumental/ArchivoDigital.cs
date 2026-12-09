using System.Security.Cryptography;
using System.Text;
using SICAFIN.Dominio.Comun;



namespace SICAFIN.Dominio.GestionDocumental;

/// <summary>Categorías documentales permitidas por <c>cmp_archivo_digital.tipo_documental</c>.</summary>
public enum TipoDocumental
{
    /// <summary>Acta institucional.</summary>
    Acta,

    /// <summary>Pagaré crediticio.</summary>
    Pagare,

    /// <summary>Contrato firmado.</summary>
    Contrato,

    /// <summary>Informe técnico o regulatorio.</summary>
    Informe,

    /// <summary>Evidencia documental de respaldo.</summary>
    Evidencia,

    /// <summary>Reporte emitido.</summary>
    Reporte,

    /// <summary>Manual normativo u operativo.</summary>
    Manual,

    /// <summary>Estado financiero.</summary>
    EstadoFinanciero,

    /// <summary>Formulario firmado (como consentimiento LOPDP).</summary>
    Formulario,
}

/// <summary>Niveles de confidencialidad permitidos por <c>cmp_archivo_digital.clasificacion</c>.</summary>
public enum ClasificacionArchivo
{
    /// <summary>Información de acceso público.</summary>
    Publica,

    /// <summary>Información de uso interno.</summary>
    Interna,

    /// <summary>Información confidencial institucional y LOPDP.</summary>
    Confidencial,

    /// <summary>Información reservada de prevención de lavado.</summary>
    ReservadaPla,
}

/// <summary>
/// Respaldo digital inmutable identificado por su huella criptográfica SHA-256
/// (<c>cmp_archivo_digital</c>; SCRUM-40).
/// </summary>
public sealed class ArchivoDigital
{
    /// <summary>Longitud exacta en caracteres hexadecimales minúsculos de la huella SHA-256.</summary>
    public const int LongitudHuellaSha256 = 64;

    /// <summary>Longitud máxima del nombre documental en base de datos.</summary>
    public const int LongitudMaximaNombre = 200;

    /// <summary>Tamaño máximo permitido para actas de sesión de órganos institucionales (20 MiB).</summary>
    public const long TamanoMaximoActaBytes = 20L * 1024L * 1024L;

    private ArchivoDigital(
        Guid archivoId,
        string nombre,
        TipoDocumental tipoDocumental,
        ClasificacionArchivo clasificacion,
        string huella,
        long tamanoBytes,
        DateTimeOffset registradoEnUtc,
        Guid registradoPor,
        Guid politicaRetencionId,
        DateOnly? conservarHasta)
    {
        ArchivoId = archivoId;
        Nombre = nombre;
        TipoDocumental = tipoDocumental;
        Clasificacion = clasificacion;
        Huella = huella;
        TamanoBytes = tamanoBytes;
        RegistradoEnUtc = registradoEnUtc;
        RegistradoPor = registradoPor;
        PoliticaRetencionId = politicaRetencionId;
        ConservarHasta = conservarHasta;
    }

    /// <summary>Identificador único del archivo (<c>cmp_archivo_digital.archivo_id</c>).</summary>
    public Guid ArchivoId { get; }

    /// <summary>Nombre descriptivo del archivo respaldado.</summary>
    public string Nombre { get; }

    /// <summary>Clasificación documental del respaldo.</summary>
    public TipoDocumental TipoDocumental { get; }

    /// <summary>Nivel de reserva del documento.</summary>
    public ClasificacionArchivo Clasificacion { get; }

    /// <summary>Huella SHA-256 en 64 caracteres hexadecimales minúsculos.</summary>
    public string Huella { get; }

    /// <summary>Tamaño del respaldo en bytes (mayor o igual a cero).</summary>
    public long TamanoBytes { get; }

    /// <summary>Marca temporal UTC de archivo.</summary>
    public DateTimeOffset RegistradoEnUtc { get; }

    /// <summary>Usuario interno que archivó el respaldo.</summary>
    public Guid RegistradoPor { get; }

    /// <summary>Política institucional de retención aplicable.</summary>
    public Guid PoliticaRetencionId { get; }

    /// <summary>Fecha límite de conservación cuando aplica.</summary>
    public DateOnly? ConservarHasta { get; }

    /// <summary>Crea y valida un respaldo digital inmutable listo para persistir.</summary>
    public static Resultado<ArchivoDigital> Crear(
        Guid archivoId,
        string nombre,
        TipoDocumental tipoDocumental,
        ClasificacionArchivo clasificacion,
        string huella,
        long tamanoBytes,
        DateTimeOffset registradoEnUtc,
        Guid registradoPor,
        Guid politicaRetencionId,
        DateOnly? conservarHasta = null)
    {
        if (archivoId == Guid.Empty)
        {
            return Error.Funcional("E-CMP-ARCHIVO-ID", "El identificador del archivo digital es obligatorio.");
        }

        var nombreLimpio = nombre?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(nombreLimpio) || nombreLimpio.Length > LongitudMaximaNombre)
        {
            return Error.Funcional(
                "E-CMP-NOMBRE-ARCHIVO",
                "El nombre del respaldo digital es obligatorio y no debe superar los 200 caracteres.");
        }

        var huellaLimpia = huella?.Trim() ?? string.Empty;
        if (!EsHuellaSha256Valida(huellaLimpia))
        {
            return Error.Funcional(
                "E-CMP-HUELLA-INVALIDA",
                "La huella del archivo debe tener exactamente 64 caracteres hexadecimales minúsculos (SHA-256).");
        }

        if (tamanoBytes < 0)
        {
            return Error.Funcional(
                "E-CMP-TAMANO-INVALIDO",
                "El tamaño del archivo digital no puede ser negativo.");
        }

        if (registradoPor == Guid.Empty)
        {
            return Error.Funcional(
                "E-SEG-SESION",
                "El respaldo digital debe atribuirse a un usuario autenticado.");
        }

        if (politicaRetencionId == Guid.Empty)
        {
            return Error.Funcional(
                "E-CMP-POLITICA-RETENCION",
                "La política de retención documental es obligatoria.");
        }

        return new ArchivoDigital(
            archivoId,
            nombreLimpio,
            tipoDocumental,
            clasificacion,
            huellaLimpia,
            tamanoBytes,
            registradoEnUtc.ToUniversalTime(),
            registradoPor,
            politicaRetencionId,
            conservarHasta);
    }

    /// <summary>
    /// Valida el contenido binario contra su huella SHA-256 y tamaño, parsea tipo documental y
    /// clasificación y construye el registro de <see cref="ArchivoDigital"/>.
    /// </summary>
    public static Resultado<ArchivoDigital> CrearValidandoContenido(
        Guid archivoId,
        string nombre,
        string? tipoDocumentalTexto,
        string? clasificacionTexto,
        string? huellaInformada,
        long tamanoInformado,
        ReadOnlySpan<byte> contenido,
        DateTimeOffset registradoEnUtc,
        Guid registradoPor,
        Guid politicaRetencionId,
        DateOnly? conservarHasta = null)
    {
        if (contenido.IsEmpty)
        {
            return Error.Funcional(
                "E-CMP-RESPALDO-VACIO",
                "El respaldo digital firmado debe incluir el contenido del archivo.");
        }

        var huellaServidor = Convert.ToHexStringLower(SHA256.HashData(contenido));
        if (!string.IsNullOrWhiteSpace(huellaInformada)
            && !string.Equals(huellaInformada.Trim(), huellaServidor, StringComparison.OrdinalIgnoreCase))
        {
            return Error.Funcional(
                "E-CMP-HUELLA-INCONSISTENTE",
                "La huella SHA-256 informada no coincide con el contenido del respaldo digital.");
        }

        if (tamanoInformado > 0 && tamanoInformado != contenido.Length)
        {
            return Error.Funcional(
                "E-CMP-TAMANO-INCONSISTENTE",
                "El tamaño informado no coincide con los bytes del respaldo digital.");
        }

        var tipo = ParsearTipoDocumental(tipoDocumentalTexto);
        if (tipo.EsFallo)
        {
            return tipo.Error;
        }

        var clasificacion = ParsearClasificacion(clasificacionTexto);
        if (clasificacion.EsFallo)
        {
            return clasificacion.Error;
        }

        return Crear(
            archivoId,
            nombre,
            tipo.Valor,
            clasificacion.Valor,
            huellaServidor,
            contenido.Length,
            registradoEnUtc,
            registradoPor,
            politicaRetencionId,
            conservarHasta);
    }

    /// <summary>
    /// Valida y archiva el acta firmada de una sesión de órgano calculando su huella SHA-256 en el
    /// servidor, bloqueando rutas inválidas o clasificaciones reservadas PLA y acotando el tamaño a
    /// <see cref="TamanoMaximoActaBytes"/> (<c>SCRUM-43</c>, OWASP ASVS V5).
    /// </summary>
    public static Resultado<ArchivoDigital> RegistrarActa(
        Guid archivoId,
        string nombre,
        ClasificacionArchivo clasificacion,
        ReadOnlySpan<byte> contenido,
        DateTimeOffset registradoEnUtc,
        Guid registradoPor,
        Guid politicaRetencionId,
        DateOnly? conservarHasta = null,
        string? huellaEsperada = null,
        long? tamanoDeclarado = null) =>
        RegistrarDocumentoConContenido(
            archivoId,
            nombre,
            TipoDocumental.Acta,
            clasificacion,
            contenido,
            registradoEnUtc,
            registradoPor,
            politicaRetencionId,
            conservarHasta,
            huellaEsperada,
            tamanoDeclarado,
            "acta");

    /// <summary>
    /// Valida y archiva una evidencia documental de respaldo calculando su huella SHA-256 en el
    /// servidor, bloqueando rutas inválidas o clasificaciones reservadas PLA y acotando el tamaño a
    /// <see cref="TamanoMaximoActaBytes"/> (<c>SCRUM-107</c>, OWASP ASVS V5).
    /// </summary>
    public static Resultado<ArchivoDigital> RegistrarEvidencia(
        Guid archivoId,
        string nombre,
        ClasificacionArchivo clasificacion,
        ReadOnlySpan<byte> contenido,
        DateTimeOffset registradoEnUtc,
        Guid registradoPor,
        Guid politicaRetencionId,
        DateOnly? conservarHasta = null,
        string? huellaEsperada = null,
        long? tamanoDeclarado = null) =>
        RegistrarDocumentoConContenido(
            archivoId,
            nombre,
            TipoDocumental.Evidencia,
            clasificacion,
            contenido,
            registradoEnUtc,
            registradoPor,
            politicaRetencionId,
            conservarHasta,
            huellaEsperada,
            tamanoDeclarado,
            "respaldo");

    /// <summary>
    /// Valida y archiva un documento habilitante calculando su huella SHA-256 en el servidor,
    /// bloqueando rutas inválidas o clasificaciones reservadas PLA y acotando el tamaño a
    /// <see cref="TamanoMaximoActaBytes"/> (<c>SCRUM-68</c>, OWASP ASVS V5).
    /// </summary>
    public static Resultado<ArchivoDigital> RegistrarDocumento(
        Guid archivoId,
        string nombre,
        TipoDocumental tipoDocumental,
        ClasificacionArchivo clasificacion,
        ReadOnlySpan<byte> contenido,
        DateTimeOffset registradoEnUtc,
        Guid registradoPor,
        Guid politicaRetencionId,
        DateOnly? conservarHasta = null,
        string? huellaEsperada = null,
        long? tamanoDeclarado = null) =>
        RegistrarDocumentoConContenido(
            archivoId,
            nombre,
            tipoDocumental,
            clasificacion,
            contenido,
            registradoEnUtc,
            registradoPor,
            politicaRetencionId,
            conservarHasta,
            huellaEsperada,
            tamanoDeclarado,
            "documento");

    private static Resultado<ArchivoDigital> RegistrarDocumentoConContenido(
        Guid archivoId,
        string nombre,
        TipoDocumental tipoDocumental,
        ClasificacionArchivo clasificacion,
        ReadOnlySpan<byte> contenido,
        DateTimeOffset registradoEnUtc,
        Guid registradoPor,
        Guid politicaRetencionId,
        DateOnly? conservarHasta,
        string? huellaEsperada,
        long? tamanoDeclarado,
        string etiquetaDocumento)
    {
        if (clasificacion is not (ClasificacionArchivo.Publica or ClasificacionArchivo.Interna or ClasificacionArchivo.Confidencial))
        {
            return Error.Funcional(
                "E-CMP-CLASIFICACION",
                $"La clasificación indicada no es válida para el {etiquetaDocumento}.");
        }

        var nombreLimpio = nombre?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(nombreLimpio)
            || nombreLimpio.Length > LongitudMaximaNombre
            || ContieneCaracteresDeRutaInseguros(nombreLimpio))
        {
            return Error.Funcional(
                "E-CMP-NOMBRE-ARCHIVO",
                $"El nombre del {etiquetaDocumento} debe tener entre 1 y 200 caracteres y no incluir rutas ni separadores.");
        }

        if (contenido.IsEmpty)
        {
            return Error.Funcional(
                "E-CMP-CONTENIDO-VACIO",
                $"El {etiquetaDocumento} no puede estar vacío.");
        }

        if (contenido.Length > TamanoMaximoActaBytes)
        {
            return Error.Funcional(
                "E-CMP-TAMANO-EXCEDIDO",
                $"El {etiquetaDocumento} excede el límite máximo permitido de 20 MiB.");
        }

        if (tamanoDeclarado.HasValue && tamanoDeclarado.Value != contenido.Length)
        {
            return Error.Funcional(
                "E-CMP-TAMANO-INCONSISTENTE",
                $"El tamaño declarado no coincide con los bytes recibidos para el {etiquetaDocumento}.");
        }

        var huellaServidor = Convert.ToHexStringLower(SHA256.HashData(contenido));
        if (!string.IsNullOrWhiteSpace(huellaEsperada))
        {
            var huellaNormalizada = huellaEsperada.Trim().ToLowerInvariant();
            if (!EsHuellaSha256Valida(huellaNormalizada)
                || !CryptographicOperations.FixedTimeEquals(
                    Encoding.ASCII.GetBytes(huellaNormalizada),
                    Encoding.ASCII.GetBytes(huellaServidor)))
            {
                return Error.Funcional(
                    "E-CMP-HUELLA-INCONSISTENTE",
                    $"La huella SHA-256 informada no coincide con el contenido del {etiquetaDocumento}.");
            }
        }

        return Crear(
            archivoId,
            nombreLimpio,
            tipoDocumental,
            clasificacion,
            huellaServidor,
            contenido.Length,
            registradoEnUtc,
            registradoPor,
            politicaRetencionId,
            conservarHasta);
    }

    private static bool ContieneCaracteresDeRutaInseguros(string nombre) =>
        nombre.Contains('/', StringComparison.Ordinal)
        || nombre.Contains('\\', StringComparison.Ordinal)
        || nombre.Contains("..", StringComparison.Ordinal)
        || nombre.Any(char.IsControl);

    /// <summary>Reconstruye una instancia desde almacenamiento confiable.</summary>
    public static ArchivoDigital Reconstruir(
        Guid archivoId,
        string nombre,
        TipoDocumental tipoDocumental,
        ClasificacionArchivo clasificacion,
        string huella,
        long tamanoBytes,
        DateTimeOffset registradoEnUtc,
        Guid registradoPor,
        Guid politicaRetencionId,
        DateOnly? conservarHasta) =>
        new(
            archivoId,
            nombre,
            tipoDocumental,
            clasificacion,
            huella,
            tamanoBytes,
            registradoEnUtc.ToUniversalTime(),
            registradoPor,
            politicaRetencionId,
            conservarHasta);

    /// <summary>
    /// Recalcula la huella SHA-256 del contenido binario y la compara en tiempo constante contra
    /// la huella registrada (<c>SCRUM-118 / CU-D14.4</c>).
    /// </summary>
    public bool VerificarIntegridad(ReadOnlySpan<byte> contenido)
    {
        if (contenido.Length != TamanoBytes)
        {
            return false;
        }

        var huellaCalculada = Convert.ToHexStringLower(SHA256.HashData(contenido));
        return CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(huellaCalculada),
            Encoding.ASCII.GetBytes(Huella));
    }

    /// <summary>Convierte un texto hacia <see cref="TipoDocumental"/> sin lanzar excepciones de flujo.</summary>
    public static Resultado<TipoDocumental> ParsearTipoDocumental(string? valor) =>
        (valor?.Trim().ToUpperInvariant()) switch
        {
            "ACTA" => TipoDocumental.Acta,
            "PAGARE" => TipoDocumental.Pagare,
            "CONTRATO" => TipoDocumental.Contrato,
            "INFORME" => TipoDocumental.Informe,
            "EVIDENCIA" => TipoDocumental.Evidencia,
            "REPORTE" => TipoDocumental.Reporte,
            "MANUAL" => TipoDocumental.Manual,
            "ESTADO_FINANCIERO" => TipoDocumental.EstadoFinanciero,
            "FORMULARIO" => TipoDocumental.Formulario,
            _ => Error.Funcional("E-CMP-TIPO-DOCUMENTAL", "El tipo documental indicado no es válido."),
        };

    /// <summary>Convierte un texto hacia <see cref="ClasificacionArchivo"/> sin lanzar excepciones de flujo.</summary>
    public static Resultado<ClasificacionArchivo> ParsearClasificacion(string? valor) =>
        (valor?.Trim().ToUpperInvariant()) switch
        {
            "PUBLICA" => ClasificacionArchivo.Publica,
            "INTERNA" => ClasificacionArchivo.Interna,
            "CONFIDENCIAL" => ClasificacionArchivo.Confidencial,
            "RESERVADA_PLA" => ClasificacionArchivo.ReservadaPla,
            _ => Error.Funcional("E-CMP-CLASIFICACION", "La clasificación del archivo digital no es válida."),
        };

    /// <summary>Devuelve el literal canónico persistido en <c>cmp_archivo_digital.tipo_documental</c>.</summary>
    public string TipoDocumentalComoTexto() => TipoDocumental switch
    {
        TipoDocumental.Acta => "ACTA",
        TipoDocumental.Pagare => "PAGARE",
        TipoDocumental.Contrato => "CONTRATO",
        TipoDocumental.Informe => "INFORME",
        TipoDocumental.Evidencia => "EVIDENCIA",
        TipoDocumental.Reporte => "REPORTE",
        TipoDocumental.Manual => "MANUAL",
        TipoDocumental.EstadoFinanciero => "ESTADO_FINANCIERO",
        TipoDocumental.Formulario => "FORMULARIO",
        _ => throw new InvalidOperationException("Tipo documental no soportado."),
    };

    /// <summary>Devuelve el literal canónico persistido en <c>cmp_archivo_digital.clasificacion</c>.</summary>
    public string ClasificacionComoTexto() => Clasificacion switch
    {
        ClasificacionArchivo.Publica => "PUBLICA",
        ClasificacionArchivo.Interna => "INTERNA",
        ClasificacionArchivo.Confidencial => "CONFIDENCIAL",
        ClasificacionArchivo.ReservadaPla => "RESERVADA_PLA",
        _ => throw new InvalidOperationException("Clasificación de archivo no soportada."),
    };

    private static bool EsHuellaSha256Valida(string huella)
    {
        if (huella.Length != LongitudHuellaSha256)
        {
            return false;
        }

        foreach (var c in huella)
        {
            var esHexMinuscula = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f');
            if (!esHexMinuscula)
            {
                return false;
            }
        }

        return true;
    }
}
