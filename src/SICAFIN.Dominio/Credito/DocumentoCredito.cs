using SICAFIN.Dominio.Comun;

using SICAFIN.Dominio.GestionDocumental;


namespace SICAFIN.Dominio.Credito;

/// <summary>Tipos de documento habilitante permitidos por <c>cre_documento_credito.tipo</c>.</summary>
public enum TipoDocumentoCredito
{
    /// <summary>Formulario de solicitud firmada.</summary>
    Solicitud,

    /// <summary>Contrato de crédito firmado.</summary>
    Contrato,

    /// <summary>Pagaré suscrito.</summary>
    Pagare,

    /// <summary>Tabla de amortización suscrita.</summary>
    Tabla,

    /// <summary>Informe de avalúo de garantía.</summary>
    Avaluo,

    /// <summary>Reporte o consulta de buró de crédito.</summary>
    Buro,

    /// <summary>Acta resolutiva asociada.</summary>
    Acta,
}

/// <summary>
/// Documento habilitante adjuntado a un expediente de crédito (<c>cre_documento_credito</c>;
/// <c>SCRUM-68 / CU-D5.2</c>).
/// </summary>
public sealed class DocumentoCredito
{
    private DocumentoCredito(
        Guid documentoCreditoId,
        Guid expedienteCreditoId,
        Guid requisitoDocumentalId,
        TipoDocumentoCredito tipo,
        Guid archivoId,
        DateOnly fecha)
    {
        DocumentoCreditoId = documentoCreditoId;
        ExpedienteCreditoId = expedienteCreditoId;
        RequisitoDocumentalId = requisitoDocumentalId;
        Tipo = tipo;
        ArchivoId = archivoId;
        Fecha = fecha;
    }

    /// <summary>Identificador único del documento (<c>cre_documento_credito.documento_credito_id</c>).</summary>
    public Guid DocumentoCreditoId { get; }

    /// <summary>Identificador del expediente de crédito al que pertenece.</summary>
    public Guid ExpedienteCreditoId { get; }

    /// <summary>Identificador del requisito documental cubierto.</summary>
    public Guid RequisitoDocumentalId { get; }

    /// <summary>Tipo documental de crédito.</summary>
    public TipoDocumentoCredito Tipo { get; }

    /// <summary>Identificador del respaldo digital inmutable en <c>cmp_archivo_digital</c>.</summary>
    public Guid ArchivoId { get; }

    /// <summary>Fecha operativa en que se adjuntó el documento.</summary>
    public DateOnly Fecha { get; }

    /// <summary>Crea y valida un documento habilitante vinculado a su archivo digital archivado.</summary>
    public static Resultado<DocumentoCredito> Crear(
        Guid documentoCreditoId,
        Guid expedienteCreditoId,
        Guid requisitoDocumentalId,
        TipoDocumentoCredito tipo,
        ArchivoDigital archivo,
        DateOnly fecha)
    {
        if (documentoCreditoId == Guid.Empty)
        {
            return Error.Funcional(
                "E-CRE-DOCUMENTO-ID",
                "El identificador del documento de crédito es obligatorio.");
        }

        if (expedienteCreditoId == Guid.Empty)
        {
            return Error.Funcional(
                "E-CRE-EXPEDIENTE-ID",
                "El identificador del expediente de crédito es obligatorio.");
        }

        if (requisitoDocumentalId == Guid.Empty)
        {
            return Error.Funcional(
                "E-CRE-REQUISITO-ID",
                "El identificador del requisito documental es obligatorio.");
        }

        if (archivo is null || archivo.ArchivoId == Guid.Empty)
        {
            return Error.Funcional(
                "E-CRE-ARCHIVO-REQUERIDO",
                "Debe adjuntar el archivo digital respaldado del documento.");
        }

        if (fecha == default)
        {
            return Error.Funcional(
                "E-CRE-FECHA-DOCUMENTO",
                "La fecha operativa del documento de crédito es obligatoria.");
        }

        return new DocumentoCredito(
            documentoCreditoId,
            expedienteCreditoId,
            requisitoDocumentalId,
            tipo,
            archivo.ArchivoId,
            fecha);
    }

    /// <summary>Reconstruye un documento de crédito desde almacenamiento confiable.</summary>
    public static DocumentoCredito Reconstruir(
        Guid documentoCreditoId,
        Guid expedienteCreditoId,
        Guid requisitoDocumentalId,
        TipoDocumentoCredito tipo,
        Guid archivoId,
        DateOnly fecha) =>
        new(documentoCreditoId, expedienteCreditoId, requisitoDocumentalId, tipo, archivoId, fecha);

    /// <summary>Convierte un texto hacia <see cref="TipoDocumentoCredito"/> sin lanzar excepciones.</summary>
    public static Resultado<TipoDocumentoCredito> ParsearTipo(string? valor) =>
        (valor?.Trim().ToUpperInvariant()) switch
        {
            "SOLICITUD" => TipoDocumentoCredito.Solicitud,
            "CONTRATO" => TipoDocumentoCredito.Contrato,
            "PAGARE" => TipoDocumentoCredito.Pagare,
            "TABLA" => TipoDocumentoCredito.Tabla,
            "AVALUO" => TipoDocumentoCredito.Avaluo,
            "BURO" => TipoDocumentoCredito.Buro,
            "ACTA" => TipoDocumentoCredito.Acta,
            _ => Error.Funcional(
                "E-CRE-TIPO-DOCUMENTO",
                "El tipo de documento de crédito indicado no es válido."),
        };

    /// <summary>Mapea el tipo de documento de crédito al <see cref="TipoDocumental"/> de <c>cmp_archivo_digital</c>.</summary>
    public static TipoDocumental MapearATipoDocumental(TipoDocumentoCredito tipo) => tipo switch
    {
        TipoDocumentoCredito.Solicitud => TipoDocumental.Formulario,
        TipoDocumentoCredito.Contrato => TipoDocumental.Contrato,
        TipoDocumentoCredito.Pagare => TipoDocumental.Pagare,
        TipoDocumentoCredito.Tabla => TipoDocumental.Reporte,
        TipoDocumentoCredito.Avaluo => TipoDocumental.Informe,
        TipoDocumentoCredito.Buro => TipoDocumental.Informe,
        TipoDocumentoCredito.Acta => TipoDocumental.Acta,
        _ => throw new InvalidOperationException("Tipo de documento de crédito no soportado."),
    };

    /// <summary>Devuelve el literal canónico persistido en <c>cre_documento_credito.tipo</c>.</summary>
    public string TipoComoTexto() => TipoComoTexto(Tipo);

    /// <summary>Devuelve el literal canónico para un <see cref="TipoDocumentoCredito"/>.</summary>
    public static string TipoComoTexto(TipoDocumentoCredito tipo) => tipo switch
    {
        TipoDocumentoCredito.Solicitud => "SOLICITUD",
        TipoDocumentoCredito.Contrato => "CONTRATO",
        TipoDocumentoCredito.Pagare => "PAGARE",
        TipoDocumentoCredito.Tabla => "TABLA",
        TipoDocumentoCredito.Avaluo => "AVALUO",
        TipoDocumentoCredito.Buro => "BURO",
        TipoDocumentoCredito.Acta => "ACTA",
        _ => throw new InvalidOperationException("Tipo de documento de crédito no soportado."),
    };
}
