using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.TiposCompartidos;

namespace SICAFIN.Dominio.Credito;

/// <summary>Estados permitidos por <c>cre_solicitud_credito.estado</c>.</summary>
public enum EstadoSolicitudCredito
{
    /// <summary>Solicitud recién ingresada, habilitada para completar expediente.</summary>
    Ingresada,

    /// <summary>Solicitud en análisis de capacidad de pago.</summary>
    EnAnalisis,

    /// <summary>Solicitud aprobada por el nivel competente.</summary>
    Aprobada,

    /// <summary>Solicitud negada.</summary>
    Negada,

    /// <summary>Solicitud desistida por el socio.</summary>
    Desistida,
}

/// <summary>
/// Solicitud de crédito del socio (<c>cre_solicitud_credito</c>; <c>SCRUM-68 / CU-D5.2</c>).
/// </summary>
public sealed class SolicitudCredito
{
    /// <summary>Longitud máxima del destino de crédito en base de datos.</summary>
    public const int LongitudMaximaDestino = 200;

    private SolicitudCredito(
        Guid solicitudId,
        Guid socioId,
        Guid productoId,
        Guid versionManualId,
        Dinero monto,
        int plazoMeses,
        string destino,
        Dinero capacidadPago,
        Tasa pctSobreActivos,
        bool socioEsDignatario,
        Guid? resolucionId,
        EstadoSolicitudCredito estado,
        ExpedienteCredito? expediente)
    {
        SolicitudId = solicitudId;
        SocioId = socioId;
        ProductoId = productoId;
        VersionManualId = versionManualId;
        Monto = monto;
        PlazoMeses = plazoMeses;
        Destino = destino;
        CapacidadPago = capacidadPago;
        PctSobreActivos = pctSobreActivos;
        SocioEsDignatario = socioEsDignatario;
        ResolucionId = resolucionId;
        Estado = estado;
        Expediente = expediente;
    }

    /// <summary>Identificador único de la solicitud (<c>cre_solicitud_credito.solicitud_id</c>).</summary>
    public Guid SolicitudId { get; }

    /// <summary>Identificador del socio solicitante.</summary>
    public Guid SocioId { get; }

    /// <summary>Identificador del producto de crédito.</summary>
    public Guid ProductoId { get; }

    /// <summary>Identificador de la versión del manual de crédito vigente al ingreso.</summary>
    public Guid VersionManualId { get; }

    /// <summary>Monto solicitado expresado en centavos enteros.</summary>
    public Dinero Monto { get; }

    /// <summary>Plazo solicitado en meses.</summary>
    public int PlazoMeses { get; }

    /// <summary>Destino declarado del crédito.</summary>
    public string Destino { get; }

    /// <summary>Capacidad de pago estimada en centavos.</summary>
    public Dinero CapacidadPago { get; }

    /// <summary>Concentración resultante sobre activos expresada en millonésimas.</summary>
    public Tasa PctSobreActivos { get; }

    /// <summary>Indica si el socio solicitante es dignatario vinculado.</summary>
    public bool SocioEsDignatario { get; }

    /// <summary>Resolución de órgano asociada cuando aplica.</summary>
    public Guid? ResolucionId { get; }

    /// <summary>Estado vigente de la solicitud.</summary>
    public EstadoSolicitudCredito Estado { get; }

    /// <summary>Expediente documental vinculado a esta solicitud, cuando está cargado.</summary>
    public ExpedienteCredito? Expediente { get; private set; }

    /// <summary>Crea una nueva solicitud en estado <see cref="EstadoSolicitudCredito.Ingresada"/>.</summary>
    public static Resultado<SolicitudCredito> Crear(
        Guid solicitudId,
        Guid socioId,
        Guid productoId,
        Guid versionManualId,
        Dinero monto,
        int plazoMeses,
        string destino,
        Dinero capacidadPago,
        Tasa pctSobreActivos,
        bool socioEsDignatario,
        ExpedienteCredito? expediente = null)
    {
        if (solicitudId == Guid.Empty)
        {
            return Error.Funcional("E-CRE-SOLICITUD-ID", "El identificador de la solicitud de crédito es obligatorio.");
        }

        if (socioId == Guid.Empty)
        {
            return Error.Funcional("E-CRE-SOCIO-ID", "El identificador del socio solicitante es obligatorio.");
        }

        if (productoId == Guid.Empty)
        {
            return Error.Funcional("E-CRE-PRODUCTO-ID", "El identificador del producto de crédito es obligatorio.");
        }

        if (versionManualId == Guid.Empty)
        {
            return Error.Funcional("E-CRE-MANUAL-ID", "La versión del manual de crédito es obligatoria.");
        }

        if (monto.Centavos <= 0)
        {
            return Error.Funcional("E-CRE-MONTO-INVALIDO", "El monto solicitado debe ser mayor que cero.");
        }

        if (plazoMeses <= 0)
        {
            return Error.Funcional("E-CRE-PLAZO-INVALIDO", "El plazo en meses debe ser mayor que cero.");
        }

        var destinoLimpio = destino?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(destinoLimpio) || destinoLimpio.Length > LongitudMaximaDestino)
        {
            return Error.Funcional("E-CRE-DESTINO", "El destino del crédito es obligatorio y no debe superar los 200 caracteres.");
        }

        if (capacidadPago.Centavos < 0)
        {
            return Error.Funcional("E-CRE-CAPACIDAD-PAGO", "La capacidad de pago no puede ser negativa.");
        }

        if (expediente is not null && expediente.SolicitudId != solicitudId)
        {
            return Error.Funcional("E-CRE-EXPEDIENTE-INCONSISTENTE", "El expediente indicado pertenece a otra solicitud.");
        }

        return new SolicitudCredito(
            solicitudId,
            socioId,
            productoId,
            versionManualId,
            monto,
            plazoMeses,
            destinoLimpio,
            capacidadPago,
            pctSobreActivos,
            socioEsDignatario,
            resolucionId: null,
            EstadoSolicitudCredito.Ingresada,
            expediente);
    }

    /// <summary>Reconstruye una solicitud existente desde almacenamiento confiable.</summary>
    public static SolicitudCredito Reconstruir(
        Guid solicitudId,
        Guid socioId,
        Guid productoId,
        Guid versionManualId,
        Dinero monto,
        int plazoMeses,
        string destino,
        Dinero capacidadPago,
        Tasa pctSobreActivos,
        bool socioEsDignatario,
        Guid? resolucionId,
        EstadoSolicitudCredito estado,
        ExpedienteCredito? expediente = null) =>
        new(
            solicitudId,
            socioId,
            productoId,
            versionManualId,
            monto,
            plazoMeses,
            destino,
            capacidadPago,
            pctSobreActivos,
            socioEsDignatario,
            resolucionId,
            estado,
            expediente);

    /// <summary>Vincula el expediente cargado a la solicitud verificando correspondencia de identificador.</summary>
    public Resultado AsociarExpediente(ExpedienteCredito expediente)
    {
        ArgumentNullException.ThrowIfNull(expediente);

        if (expediente.SolicitudId != SolicitudId)
        {
            return Error.Funcional(
                "E-CRE-EXPEDIENTE-INCONSISTENTE",
                "El expediente indicado no pertenece a esta solicitud de crédito.");
        }

        Expediente = expediente;
        return Resultado.Exito();
    }

    /// <summary>
    /// Adjunta un documento habilitante al expediente verificando que la solicitud esté en estado
    /// <see cref="EstadoSolicitudCredito.Ingresada"/> y que el requisito corresponda al producto
    /// (<c>SolicitudCredito.adjuntarDocumento</c>; <c>SCRUM-68 / CU-D5.2</c>).
    /// </summary>
    public Resultado<DocumentoCredito> AdjuntarDocumento(
        Guid documentoCreditoId,
        RequisitoDocumental requisito,
        TipoDocumentoCredito tipo,
        ArchivoDigital archivo,
        DateOnly fecha)
    {
        if (Estado != EstadoSolicitudCredito.Ingresada)
        {
            return Error.Funcional(
                "E-CRE-SOLICITUD-ESTADO",
                "Solo se pueden adjuntar documentos a una solicitud de crédito en estado INGRESADA.");
        }

        if (Expediente is null)
        {
            return Error.Funcional(
                "E-CRE-EXPEDIENTE-NO-ENCONTRADO",
                "La solicitud de crédito no tiene un expediente documental asociado.");
        }

        if (requisito is null)
        {
            return Error.Funcional(
                "E-CRE-REQUISITO-ID",
                "Debe especificar el requisito documental del documento adjuntado.");
        }

        if (requisito.ProductoId != ProductoId)
        {
            return Error.Funcional(
                "E-CRE-REQUISITO-NO-CORRESPONDE",
                "El requisito documental indicado no corresponde al producto de la solicitud de crédito.");
        }

        return Expediente.AdjuntarDocumento(documentoCreditoId, requisito, tipo, archivo, fecha);
    }

    /// <summary>Devuelve el literal canónico persistido en <c>cre_solicitud_credito.estado</c>.</summary>
    public string EstadoComoTexto() => Estado switch
    {
        EstadoSolicitudCredito.Ingresada => "INGRESADA",
        EstadoSolicitudCredito.EnAnalisis => "EN_ANALISIS",
        EstadoSolicitudCredito.Aprobada => "APROBADA",
        EstadoSolicitudCredito.Negada => "NEGADA",
        EstadoSolicitudCredito.Desistida => "DESISTIDA",
        _ => throw new InvalidOperationException("Estado de solicitud de crédito no soportado."),
    };

    /// <summary>Convierte un texto hacia <see cref="EstadoSolicitudCredito"/> sin lanzar excepciones.</summary>
    public static Resultado<EstadoSolicitudCredito> ParsearEstado(string? valor) =>
        (valor?.Trim().ToUpperInvariant()) switch
        {
            "INGRESADA" => EstadoSolicitudCredito.Ingresada,
            "EN_ANALISIS" => EstadoSolicitudCredito.EnAnalisis,
            "APROBADA" => EstadoSolicitudCredito.Aprobada,
            "NEGADA" => EstadoSolicitudCredito.Negada,
            "DESISTIDA" => EstadoSolicitudCredito.Desistida,
            _ => Error.Funcional(
                "E-CRE-ESTADO-SOLICITUD",
                "El estado de la solicitud de crédito indicado no es válido."),
        };
}
