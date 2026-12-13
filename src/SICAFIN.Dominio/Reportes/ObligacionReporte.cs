using SICAFIN.Dominio.Comun;


namespace SICAFIN.Dominio.Reportes;

/// <summary>Periodicidad de entrega de una obligación de reporte (<c>rep_obligacion_reporte.periodicidad</c>).</summary>
public enum PeriodicidadReporte
{
    Mensual,
    Trimestral,
    Anual,
    PorEvento,
}

/// <summary>Formato oficial exigido para la obligación de reporte (<c>rep_obligacion_reporte.formato</c>).</summary>
public enum FormatoReporte
{
    Xml,
    Txt,
    Zip,
    Pdf,
    ZipXmlMd5,
    XmlUafe,
}

/// <summary>
/// Obligación de reporte regulatorio creada por una norma
/// (<c>rep_obligacion_reporte</c>).
/// </summary>
public sealed class ObligacionReporte
{
    public const int LongitudMaximaCodigo = 200;

    private ObligacionReporte(
        Guid obligacionId,
        Guid enteId,
        Guid normaId,
        Guid? estructuraId,
        string codigo,
        PeriodicidadReporte periodicidad,
        int? diaLimite,
        int plazoDiasEvento,
        FormatoReporte formato)
    {
        ObligacionId = obligacionId;
        EnteId = enteId;
        NormaId = normaId;
        EstructuraId = estructuraId;
        Codigo = codigo;
        Periodicidad = periodicidad;
        DiaLimite = diaLimite;
        PlazoDiasEvento = plazoDiasEvento;
        Formato = formato;
    }

    public Guid ObligacionId { get; }

    public Guid EnteId { get; }

    public Guid NormaId { get; }

    public Guid? EstructuraId { get; }

    public string Codigo { get; }

    public PeriodicidadReporte Periodicidad { get; }

    public int? DiaLimite { get; }

    public int PlazoDiasEvento { get; }

    public FormatoReporte Formato { get; }

    /// <summary>Crea una obligación de reporte validando código, periodicidad y plazos.</summary>
    public static Resultado<ObligacionReporte> Crear(
        Guid enteId,
        Guid normaId,
        Guid? estructuraId,
        string codigo,
        PeriodicidadReporte periodicidad,
        int? diaLimite,
        int plazoDiasEvento,
        FormatoReporte formato,
        Guid? obligacionId = null)
    {
        var id = obligacionId ?? Guid.CreateVersion7();
        if (id == Guid.Empty)
        {
            return Error.Funcional("E-REP-OBL-ID", "El identificador de la obligación de reporte no puede estar vacío.");
        }

        if (enteId == Guid.Empty)
        {
            return Error.Funcional("E-REP-OBL-ENTE", "El ente destinatario de la obligación de reporte es obligatorio.");
        }

        if (normaId == Guid.Empty)
        {
            return Error.Funcional("E-REP-OBL-NORMA", "La norma que origina la obligación de reporte es obligatoria.");
        }

        if (estructuraId is { } est && est == Guid.Empty)
        {
            return Error.Funcional("E-REP-OBL-ESTRUCTURA", "La estructura de reporte debe ser un identificador válido o quedar vacía.");
        }

        var codigoLimpio = codigo?.Trim() ?? string.Empty;
        if (codigoLimpio.Length == 0 || codigoLimpio.Length > LongitudMaximaCodigo)
        {
            return Error.Funcional("E-REP-OBL-CODIGO", $"El código de la obligación de reporte es obligatorio y admite hasta {LongitudMaximaCodigo} caracteres.");
        }

        if (!Enum.IsDefined(periodicidad) || !Enum.IsDefined(formato))
        {
            return Error.Funcional("E-REP-OBL-DATOS", "La periodicidad y el formato de entrega deben estar definidos.");
        }

        if (diaLimite is < 0)
        {
            return Error.Funcional("E-REP-OBL-DIA", "El día límite de entrega debe ser mayor o igual a cero.");
        }

        if (plazoDiasEvento < 0)
        {
            return Error.Funcional("E-REP-OBL-PLAZO", "El plazo en días por evento debe ser mayor o igual a cero.");
        }

        if (periodicidad == PeriodicidadReporte.PorEvento && plazoDiasEvento == 0)
        {
            return Error.Funcional("E-REP-OBL-PLAZO", "Una obligación POR_EVENTO requiere un plazo en días mayor a cero.");
        }

        return new ObligacionReporte(
            id,
            enteId,
            normaId,
            estructuraId,
            codigoLimpio,
            periodicidad,
            diaLimite,
            plazoDiasEvento,
            formato);
    }

    /// <summary>Reconstruye una obligación de reporte desde <c>rep_obligacion_reporte</c>.</summary>
    public static ObligacionReporte Reconstruir(
        Guid obligacionId,
        Guid enteId,
        Guid normaId,
        Guid? estructuraId,
        string codigo,
        PeriodicidadReporte periodicidad,
        int? diaLimite,
        int plazoDiasEvento,
        FormatoReporte formato) =>
        new(
            obligacionId,
            enteId,
            normaId,
            estructuraId,
            codigo,
            periodicidad,
            diaLimite,
            plazoDiasEvento,
            formato);

    public string PeriodicidadComoTexto() => Periodicidad switch
    {
        PeriodicidadReporte.Mensual => "MENSUAL",
        PeriodicidadReporte.Trimestral => "TRIMESTRAL",
        PeriodicidadReporte.Anual => "ANUAL",
        PeriodicidadReporte.PorEvento => "POR_EVENTO",
        _ => throw new InvalidOperationException($"Periodicidad no soportada: {Periodicidad}."),
    };

    public string FormatoComoTexto() => Formato switch
    {
        FormatoReporte.Xml => "XML",
        FormatoReporte.Txt => "TXT",
        FormatoReporte.Zip => "ZIP",
        FormatoReporte.Pdf => "PDF",
        FormatoReporte.ZipXmlMd5 => "ZIP_XML_MD5",
        FormatoReporte.XmlUafe => "XML_UAFE",
        _ => throw new InvalidOperationException($"Formato no soportado: {Formato}."),
    };

    public static Resultado<PeriodicidadReporte> ParsearPeriodicidad(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            return Error.Funcional("E-REP-OBL-PERIODICIDAD", "La periodicidad de la obligación es obligatoria.");
        }

        return texto.Trim().ToUpperInvariant() switch
        {
            "MENSUAL" => PeriodicidadReporte.Mensual,
            "TRIMESTRAL" => PeriodicidadReporte.Trimestral,
            "ANUAL" => PeriodicidadReporte.Anual,
            "POR_EVENTO" => PeriodicidadReporte.PorEvento,
            _ => Error.Funcional("E-REP-OBL-PERIODICIDAD", "La periodicidad debe ser MENSUAL, TRIMESTRAL, ANUAL o POR_EVENTO."),
        };
    }

    public static Resultado<FormatoReporte> ParsearFormato(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            return Error.Funcional("E-REP-OBL-FORMATO", "El formato de la obligación es obligatorio.");
        }

        return texto.Trim().ToUpperInvariant() switch
        {
            "XML" => FormatoReporte.Xml,
            "TXT" => FormatoReporte.Txt,
            "ZIP" => FormatoReporte.Zip,
            "PDF" => FormatoReporte.Pdf,
            "ZIP_XML_MD5" => FormatoReporte.ZipXmlMd5,
            "XML_UAFE" => FormatoReporte.XmlUafe,
            _ => Error.Funcional("E-REP-OBL-FORMATO", "El formato debe ser XML, TXT, ZIP, PDF, ZIP_XML_MD5 o XML_UAFE."),
        };
    }
}
