using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.GestionDocumental;

/// <summary>Clasificación financiera de documentos archivados en expedientes de SICAFIN.</summary>
public enum CategoriaDocumentoFinanciero
{
    Cedula,
    CertificadoLaboral,
    JustificacionIngresos,
    ComprobanteDomicilio,
    FichaSocio,
    SolicitudIngreso,
    ConsentimientoLopdp,
    ContratoAhorro,
    ContratoCredito,
    Pagare,
    TablaAmortizacion,
    CertificadoAportacion,
    ComprobanteDeposito,
    ComprobanteRetiro,
    ComprobanteTransferencia,
    ComprobantePago,
    ComprobanteDesembolso,
    ComprobanteReverso,
    ComprobanteContable,
    ArqueoCierre,
    EstadoFinanciero,
    AutorizacionExterna,
    Garantia,
    Otro
}

/// <summary>Origen de emisión del documento financiero.</summary>
public enum OrigenDocumentoFinanciero
{
    Recibido,
    Generado
}

/// <summary>Estado del ciclo de vida del documento financiero.</summary>
public enum EstadoCicloDocumento
{
    Generado,
    Firmado,
    Vigente,
    Historico,
    Anulado
}

/// <summary>Entidad de negocio a la cual pertenece el expediente documental.</summary>
public enum EntidadDocumentoFinanciero
{
    Persona,
    Socio,
    CuentaAhorro,
    Credito,
    Aportacion,
    Fondo,
    Transaccion,
    Asiento,
    Autorizacion,
    Institucion
}

/// <summary>
/// Documento financiero o comprobante fuente archivado con trazabilidad inmutable
/// (<c>doc_documento_financiero</c>). Una copia firmada se registra siempre como nuevo documento
/// vinculado mediante <see cref="DocumentoOrigenId"/> sin sobrescribir el original generado.
/// </summary>
public sealed class DocumentoFinanciero
{
    private DocumentoFinanciero(
        Guid documentoId,
        Guid archivoId,
        CategoriaDocumentoFinanciero categoria,
        OrigenDocumentoFinanciero origen,
        EstadoCicloDocumento estadoCiclo,
        Guid? documentoOrigenId,
        EntidadDocumentoFinanciero entidadTipo,
        Guid entidadId,
        string? numeroDocumento,
        string? plantillaVersion,
        Guid registradoPor,
        DateTimeOffset registradoEn)
    {
        DocumentoId = documentoId;
        ArchivoId = archivoId;
        Categoria = categoria;
        Origen = origen;
        EstadoCiclo = estadoCiclo;
        DocumentoOrigenId = documentoOrigenId;
        EntidadTipo = entidadTipo;
        EntidadId = entidadId;
        NumeroDocumento = numeroDocumento;
        PlantillaVersion = plantillaVersion;
        RegistradoPor = registradoPor;
        RegistradoEn = registradoEn;
    }

    public Guid DocumentoId { get; }
    public Guid ArchivoId { get; }
    public CategoriaDocumentoFinanciero Categoria { get; }
    public OrigenDocumentoFinanciero Origen { get; }
    public EstadoCicloDocumento EstadoCiclo { get; }
    public Guid? DocumentoOrigenId { get; }
    public EntidadDocumentoFinanciero EntidadTipo { get; }
    public Guid EntidadId { get; }
    public string? NumeroDocumento { get; }
    public string? PlantillaVersion { get; }
    public Guid RegistradoPor { get; }
    public DateTimeOffset RegistradoEn { get; }

    public static Resultado<DocumentoFinanciero> Crear(
        Guid documentoId,
        Guid archivoId,
        CategoriaDocumentoFinanciero categoria,
        OrigenDocumentoFinanciero origen,
        EstadoCicloDocumento estadoCiclo,
        Guid? documentoOrigenId,
        EntidadDocumentoFinanciero entidadTipo,
        Guid entidadId,
        string? numeroDocumento,
        string? plantillaVersion,
        Guid registradoPor,
        DateTimeOffset registradoEn)
    {
        if (documentoId == Guid.Empty)
        {
            return Error.Funcional("E-DOC-FIN-ID", "El identificador del documento financiero es obligatorio.");
        }

        if (archivoId == Guid.Empty)
        {
            return Error.Funcional("E-DOC-FIN-ARC", "El archivo digital asociado es obligatorio.");
        }

        if (entidadId == Guid.Empty)
        {
            return Error.Funcional("E-DOC-FIN-ENT", "El identificador de la entidad asociada es obligatorio.");
        }

        if (documentoOrigenId.HasValue)
        {
            if (documentoOrigenId.Value == Guid.Empty)
            {
                return Error.Funcional("E-DOC-FIN-ORI", "El documento de origen no puede ser vacío.");
            }

            if (documentoOrigenId.Value == documentoId)
            {
                return Error.Funcional("E-DOC-FIN-ORI", "Un documento no puede referenciarse a sí mismo como origen.");
            }
        }

        string? numeroLimpio = null;
        if (!string.IsNullOrWhiteSpace(numeroDocumento))
        {
            numeroLimpio = numeroDocumento.Trim();
            if (numeroLimpio.Length > 80)
            {
                return Error.Funcional("E-DOC-FIN-NUM", "El número de documento no puede superar 80 caracteres.");
            }
        }

        string? plantillaLimpia = null;
        if (!string.IsNullOrWhiteSpace(plantillaVersion))
        {
            plantillaLimpia = plantillaVersion.Trim();
            if (plantillaLimpia.Length > 40)
            {
                return Error.Funcional("E-DOC-FIN-PLT", "La versión de plantilla no puede superar 40 caracteres.");
            }
        }

        if (registradoPor == Guid.Empty)
        {
            return Error.Funcional("E-DOC-FIN-USR", "El usuario que registra el documento es obligatorio.");
        }

        return new DocumentoFinanciero(
            documentoId,
            archivoId,
            categoria,
            origen,
            estadoCiclo,
            documentoOrigenId,
            entidadTipo,
            entidadId,
            numeroLimpio,
            plantillaLimpia,
            registradoPor,
            registradoEn);
    }

    /// <summary>
    /// Crea la versión firmada vinculada a un documento previamente emitido sin sobrescribir el original.
    /// </summary>
    public Resultado<DocumentoFinanciero> CrearVersionFirmada(
        Guid nuevoDocumentoId,
        Guid nuevoArchivoId,
        Guid registradoPor,
        DateTimeOffset registradoEn)
    {
        if (EstadoCiclo == EstadoCicloDocumento.Anulado)
        {
            return Error.Funcional("E-DOC-FIN-ANU", "No se puede registrar una versión firmada de un documento anulado.");
        }

        if (nuevoArchivoId == ArchivoId)
        {
            return Error.Funcional("E-DOC-FIN-ARC", "La versión firmada debe asociarse a un nuevo archivo digital firmado.");
        }

        return Crear(
            nuevoDocumentoId,
            nuevoArchivoId,
            Categoria,
            OrigenDocumentoFinanciero.Recibido,
            EstadoCicloDocumento.Firmado,
            DocumentoId,
            EntidadTipo,
            EntidadId,
            NumeroDocumento,
            PlantillaVersion,
            registradoPor,
            registradoEn);
    }

    public static DocumentoFinanciero Reconstruir(
        Guid documentoId,
        Guid archivoId,
        CategoriaDocumentoFinanciero categoria,
        OrigenDocumentoFinanciero origen,
        EstadoCicloDocumento estadoCiclo,
        Guid? documentoOrigenId,
        EntidadDocumentoFinanciero entidadTipo,
        Guid entidadId,
        string? numeroDocumento,
        string? plantillaVersion,
        Guid registradoPor,
        DateTimeOffset registradoEn) =>
        new(
            documentoId,
            archivoId,
            categoria,
            origen,
            estadoCiclo,
            documentoOrigenId,
            entidadTipo,
            entidadId,
            numeroDocumento,
            plantillaVersion,
            registradoPor,
            registradoEn);

    public static string CategoriaASql(CategoriaDocumentoFinanciero categoria) => categoria switch
    {
        CategoriaDocumentoFinanciero.Cedula => "CEDULA",
        CategoriaDocumentoFinanciero.CertificadoLaboral => "CERTIFICADO_LABORAL",
        CategoriaDocumentoFinanciero.JustificacionIngresos => "JUSTIFICACION_INGRESOS",
        CategoriaDocumentoFinanciero.ComprobanteDomicilio => "COMPROBANTE_DOMICILIO",
        CategoriaDocumentoFinanciero.FichaSocio => "FICHA_SOCIO",
        CategoriaDocumentoFinanciero.SolicitudIngreso => "SOLICITUD_INGRESO",
        CategoriaDocumentoFinanciero.ConsentimientoLopdp => "CONSENTIMIENTO_LOPDP",
        CategoriaDocumentoFinanciero.ContratoAhorro => "CONTRATO_AHORRO",
        CategoriaDocumentoFinanciero.ContratoCredito => "CONTRATO_CREDITO",
        CategoriaDocumentoFinanciero.Pagare => "PAGARE",
        CategoriaDocumentoFinanciero.TablaAmortizacion => "TABLA_AMORTIZACION",
        CategoriaDocumentoFinanciero.CertificadoAportacion => "CERTIFICADO_APORTACION",
        CategoriaDocumentoFinanciero.ComprobanteDeposito => "COMPROBANTE_DEPOSITO",
        CategoriaDocumentoFinanciero.ComprobanteRetiro => "COMPROBANTE_RETIRO",
        CategoriaDocumentoFinanciero.ComprobanteTransferencia => "COMPROBANTE_TRANSFERENCIA",
        CategoriaDocumentoFinanciero.ComprobantePago => "COMPROBANTE_PAGO",
        CategoriaDocumentoFinanciero.ComprobanteDesembolso => "COMPROBANTE_DESEMBOLSO",
        CategoriaDocumentoFinanciero.ComprobanteReverso => "COMPROBANTE_REVERSO",
        CategoriaDocumentoFinanciero.ComprobanteContable => "COMPROBANTE_CONTABLE",
        CategoriaDocumentoFinanciero.ArqueoCierre => "ARQUEO_CIERRE",
        CategoriaDocumentoFinanciero.EstadoFinanciero => "ESTADO_FINANCIERO",
        CategoriaDocumentoFinanciero.AutorizacionExterna => "AUTORIZACION_EXTERNA",
        CategoriaDocumentoFinanciero.Garantia => "GARANTIA",
        CategoriaDocumentoFinanciero.Otro => "OTRO",
        _ => throw new ArgumentOutOfRangeException(nameof(categoria), categoria, "Categoría documental no soportada.")
    };

    public static CategoriaDocumentoFinanciero CategoriaDesdeSql(string valor) => valor switch
    {
        "CEDULA" => CategoriaDocumentoFinanciero.Cedula,
        "CERTIFICADO_LABORAL" => CategoriaDocumentoFinanciero.CertificadoLaboral,
        "JUSTIFICACION_INGRESOS" => CategoriaDocumentoFinanciero.JustificacionIngresos,
        "COMPROBANTE_DOMICILIO" => CategoriaDocumentoFinanciero.ComprobanteDomicilio,
        "FICHA_SOCIO" => CategoriaDocumentoFinanciero.FichaSocio,
        "SOLICITUD_INGRESO" => CategoriaDocumentoFinanciero.SolicitudIngreso,
        "CONSENTIMIENTO_LOPDP" => CategoriaDocumentoFinanciero.ConsentimientoLopdp,
        "CONTRATO_AHORRO" => CategoriaDocumentoFinanciero.ContratoAhorro,
        "CONTRATO_CREDITO" => CategoriaDocumentoFinanciero.ContratoCredito,
        "PAGARE" => CategoriaDocumentoFinanciero.Pagare,
        "TABLA_AMORTIZACION" => CategoriaDocumentoFinanciero.TablaAmortizacion,
        "CERTIFICADO_APORTACION" => CategoriaDocumentoFinanciero.CertificadoAportacion,
        "COMPROBANTE_DEPOSITO" => CategoriaDocumentoFinanciero.ComprobanteDeposito,
        "COMPROBANTE_RETIRO" => CategoriaDocumentoFinanciero.ComprobanteRetiro,
        "COMPROBANTE_TRANSFERENCIA" => CategoriaDocumentoFinanciero.ComprobanteTransferencia,
        "COMPROBANTE_PAGO" => CategoriaDocumentoFinanciero.ComprobantePago,
        "COMPROBANTE_DESEMBOLSO" => CategoriaDocumentoFinanciero.ComprobanteDesembolso,
        "COMPROBANTE_REVERSO" => CategoriaDocumentoFinanciero.ComprobanteReverso,
        "COMPROBANTE_CONTABLE" => CategoriaDocumentoFinanciero.ComprobanteContable,
        "ARQUEO_CIERRE" => CategoriaDocumentoFinanciero.ArqueoCierre,
        "ESTADO_FINANCIERO" => CategoriaDocumentoFinanciero.EstadoFinanciero,
        "AUTORIZACION_EXTERNA" => CategoriaDocumentoFinanciero.AutorizacionExterna,
        "GARANTIA" => CategoriaDocumentoFinanciero.Garantia,
        "OTRO" => CategoriaDocumentoFinanciero.Otro,
        _ => throw new ArgumentOutOfRangeException(nameof(valor), valor, "Categoría documental no reconocida.")
    };

    public static string OrigenASql(OrigenDocumentoFinanciero origen) => origen switch
    {
        OrigenDocumentoFinanciero.Recibido => "RECIBIDO",
        OrigenDocumentoFinanciero.Generado => "GENERADO",
        _ => throw new ArgumentOutOfRangeException(nameof(origen), origen, "Origen documental no soportado.")
    };

    public static OrigenDocumentoFinanciero OrigenDesdeSql(string valor) => valor switch
    {
        "RECIBIDO" => OrigenDocumentoFinanciero.Recibido,
        "GENERADO" => OrigenDocumentoFinanciero.Generado,
        _ => throw new ArgumentOutOfRangeException(nameof(valor), valor, "Origen documental no reconocido.")
    };

    public static string EstadoCicloASql(EstadoCicloDocumento estado) => estado switch
    {
        EstadoCicloDocumento.Generado => "GENERADO",
        EstadoCicloDocumento.Firmado => "FIRMADO",
        EstadoCicloDocumento.Vigente => "VIGENTE",
        EstadoCicloDocumento.Historico => "HISTORICO",
        EstadoCicloDocumento.Anulado => "ANULADO",
        _ => throw new ArgumentOutOfRangeException(nameof(estado), estado, "Estado de ciclo documental no soportado.")
    };

    public static EstadoCicloDocumento EstadoCicloDesdeSql(string valor) => valor switch
    {
        "GENERADO" => EstadoCicloDocumento.Generado,
        "FIRMADO" => EstadoCicloDocumento.Firmado,
        "VIGENTE" => EstadoCicloDocumento.Vigente,
        "HISTORICO" => EstadoCicloDocumento.Historico,
        "ANULADO" => EstadoCicloDocumento.Anulado,
        _ => throw new ArgumentOutOfRangeException(nameof(valor), valor, "Estado de ciclo documental no reconocido.")
    };

    public static string EntidadASql(EntidadDocumentoFinanciero entidad) => entidad switch
    {
        EntidadDocumentoFinanciero.Persona => "PERSONA",
        EntidadDocumentoFinanciero.Socio => "SOCIO",
        EntidadDocumentoFinanciero.CuentaAhorro => "CUENTA_AHORRO",
        EntidadDocumentoFinanciero.Credito => "CREDITO",
        EntidadDocumentoFinanciero.Aportacion => "APORTACION",
        EntidadDocumentoFinanciero.Fondo => "FONDO",
        EntidadDocumentoFinanciero.Transaccion => "TRANSACCION",
        EntidadDocumentoFinanciero.Asiento => "ASIENTO",
        EntidadDocumentoFinanciero.Autorizacion => "AUTORIZACION",
        EntidadDocumentoFinanciero.Institucion => "INSTITUCION",
        _ => throw new ArgumentOutOfRangeException(nameof(entidad), entidad, "Tipo de entidad documental no soportado.")
    };

    public static EntidadDocumentoFinanciero EntidadDesdeSql(string valor) => valor switch
    {
        "PERSONA" => EntidadDocumentoFinanciero.Persona,
        "SOCIO" => EntidadDocumentoFinanciero.Socio,
        "CUENTA_AHORRO" => EntidadDocumentoFinanciero.CuentaAhorro,
        "CREDITO" => EntidadDocumentoFinanciero.Credito,
        "APORTACION" => EntidadDocumentoFinanciero.Aportacion,
        "FONDO" => EntidadDocumentoFinanciero.Fondo,
        "TRANSACCION" => EntidadDocumentoFinanciero.Transaccion,
        "ASIENTO" => EntidadDocumentoFinanciero.Asiento,
        "AUTORIZACION" => EntidadDocumentoFinanciero.Autorizacion,
        "INSTITUCION" => EntidadDocumentoFinanciero.Institucion,
        _ => throw new ArgumentOutOfRangeException(nameof(valor), valor, "Tipo de entidad documental no reconocido.")
    };
}
