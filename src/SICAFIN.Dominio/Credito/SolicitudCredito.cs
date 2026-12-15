using SICAFIN.Dominio.Comun;

using SICAFIN.Dominio.GestionDocumental;

using SICAFIN.Dominio.Productos;

using SICAFIN.Dominio.Regulacion;


namespace SICAFIN.Dominio.Credito;

/// <summary>Resultado de dominio al presentar una solicitud de crédito con su expediente inicial.</summary>
public sealed record SolicitudCreditoPresentada(
    SolicitudCredito Solicitud,
    bool AlertaConcentracionNoventaPorCiento,
    string? MensajeAlertaConcentracion);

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
/// Solicitud de crédito del socio (<c>cre_solicitud_credito</c>).
/// </summary>
public sealed class SolicitudCredito
{
    /// <summary>Longitud máxima del destino de crédito en base de datos.</summary>
    public const int LongitudMaximaDestino = 200;

    /// <summary>Longitud máxima del motivo de desistimiento de la solicitud.</summary>
    public const int LongitudMaximaMotivoDesistimiento = 500;

    /// <summary>Longitud máxima del motivo de negación en comité.</summary>
    public const int LongitudMaximaMotivoNegacion = 2000;

    private SolicitudCredito(
        Guid solicitudId,
        Guid socioId,
        Guid productoId,
        Guid? versionManualId,
        Guid? versionPoliticaId,
        Dinero monto,
        int plazoMeses,
        string destino,
        Dinero capacidadPago,
        Tasa pctSobreActivos,
        bool socioEsDignatario,
        Guid? resolucionId,
        EstadoSolicitudCredito estado,
        ExpedienteCredito? expediente,
        Guid? autorizacionExternaId = null)
    {
        SolicitudId = solicitudId;
        SocioId = socioId;
        ProductoId = productoId;
        VersionManualId = versionManualId;
        VersionPoliticaId = versionPoliticaId;
        Monto = monto;
        PlazoMeses = plazoMeses;
        Destino = destino;
        CapacidadPago = capacidadPago;
        PctSobreActivos = pctSobreActivos;
        SocioEsDignatario = socioEsDignatario;
        ResolucionId = resolucionId;
        AutorizacionExternaId = autorizacionExternaId;
        Estado = estado;
        Expediente = expediente;
    }

    /// <summary>Identificador único de la solicitud (<c>cre_solicitud_credito.solicitud_id</c>).</summary>
    public Guid SolicitudId { get; }

    /// <summary>Identificador del socio solicitante.</summary>
    public Guid SocioId { get; }

    /// <summary>Identificador del producto de crédito.</summary>
    public Guid ProductoId { get; }

    /// <summary>Identificador histórico de la versión del manual de crédito (legado PLA, nullable desde v15).</summary>
    public Guid? VersionManualId { get; }

    /// <summary>Identificador de la versión de política institucional de crédito vigente (<c>doc_version_politica</c>).</summary>
    public Guid? VersionPoliticaId { get; }

    /// <summary>Identificador de la autorización externa que respalda la aprobación (<c>aut_referencia_autorizacion</c>).</summary>
    public Guid? AutorizacionExternaId { get; private set; }

    /// <summary>Indica si la solicitud cuenta con un respaldo formal de aprobación (resolución interna o autorización externa).</summary>
    public bool TieneRespaldoAprobacion =>
        (ResolucionId is { } r && r != Guid.Empty)
        || (AutorizacionExternaId is { } a && a != Guid.Empty);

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
    public Guid? ResolucionId { get; private set; }

    /// <summary>Estado vigente de la solicitud.</summary>
    public EstadoSolicitudCredito Estado { get; private set; }

    /// <summary>Expediente documental vinculado a esta solicitud, cuando está cargado.</summary>
    public ExpedienteCredito? Expediente { get; private set; }

    /// <summary>Análisis de capacidad de pago registrado para esta solicitud, cuando existe.</summary>
    public AnalisisCredito? Analisis { get; private set; }

    /// <summary>Crea una nueva solicitud en estado <see cref="EstadoSolicitudCredito.Ingresada"/>.</summary>
    public static Resultado<SolicitudCredito> Crear(
        Guid solicitudId,
        Guid socioId,
        Guid productoId,
        Guid? versionManualId,
        Dinero monto,
        int plazoMeses,
        string destino,
        Dinero capacidadPago,
        Tasa pctSobreActivos,
        bool socioEsDignatario,
        ExpedienteCredito? expediente = null,
        Guid? versionPoliticaId = null)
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

        var manualValido = versionManualId is { } mid && mid != Guid.Empty ? mid : (Guid?)null;
        var politicaValida = versionPoliticaId is { } pid && pid != Guid.Empty ? pid : (Guid?)null;
        if ((manualValido is null) == (politicaValida is null))
        {
            return Error.Funcional(
                "E-CRE-MANUAL-ID",
                "La solicitud debe referenciar exactamente una fuente vigente: política institucional o manual de crédito, nunca ambas.");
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
            manualValido,
            politicaValida,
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

    /// <summary>
    /// Presenta una nueva solicitud de crédito validando que el socio esté
    /// <c>ACTIVO</c>, que el producto admita monto/plazo/garantes/perfil/antigüedad/créditos simultáneos,
    /// que se cumpla <c>PCT_CRED_SOCIO</c> vigente sobre activos totales y abriendo automáticamente
    /// su <see cref="ExpedienteCredito"/> en estado <see cref="EstadoExpedienteCredito.Incompleto"/>.
    /// </summary>
    public static Resultado<SolicitudCreditoPresentada> Presentar(
        Guid solicitudId,
        Guid expedienteCreditoId,
        Guid socioId,
        string estadoSocio,
        DateOnly fechaIngresoSocio,
        DateOnly fechaNacimientoSocio,
        string? generoSocio,
        Dinero ingresoMensualSocio,
        bool socioEsDignatario,
        ProductoCredito producto,
        Guid? versionManualId,
        Dinero monto,
        int plazoMeses,
        string destino,
        Dinero capacidadPago,
        string ubicacionFisicaExpediente,
        int garantesPropuestos,
        Dinero saldoVigenteCreditosSocio,
        int creditosVigentesSocio,
        Dinero activosTotales,
        Tasa pctMaxCreditoSocio,
        DateOnly fechaOperativa,
        int antiguedadMinimaMeses = ProductoCredito.AntiguedadMinimaMesesDefecto,
        int maxCreditosSimultaneos = ProductoCredito.MaxCreditosSimultaneosDefecto,
        Guid? versionPoliticaId = null)
    {
        ArgumentNullException.ThrowIfNull(producto);

        if (!string.Equals(estadoSocio?.Trim(), "ACTIVO", StringComparison.OrdinalIgnoreCase))
        {
            return Error.Funcional(
                "E-CRE-SOCIO-INACTIVO",
                "Solo un socio en estado ACTIVO puede presentar una solicitud de crédito.");
        }

        if (fechaOperativa == default)
        {
            return Error.Funcional(
                CodigosError.Reg013,
                "No existe una fecha operativa abierta para presentar la solicitud de crédito.");
        }

        if (saldoVigenteCreditosSocio.Centavos < 0)
        {
            return Error.Funcional(
                "E-CRE-SALDO-VIGENTE-INVALIDO",
                "El saldo vigente de créditos del socio no puede ser negativo.");
        }

        if (activosTotales.Centavos <= 0)
        {
            return Error.Funcional(
                "E-CRE-ACTIVOS-SIN-BALANCE",
                "No existe un balance contable con activos positivos para evaluar el límite PCT_CRED_SOCIO.");
        }

        var edadSocio = CalcularAniosCompletos(fechaNacimientoSocio, fechaOperativa);
        var mesesAntiguedad = CalcularMesesCompletos(fechaIngresoSocio, fechaOperativa);

        var admision = producto.EvaluarAdmision(
            edadSocio,
            ingresoMensualSocio,
            monto,
            plazoMeses,
            garantesPropuestos,
            mesesAntiguedad,
            creditosVigentesSocio,
            fechaOperativa,
            generoSocio,
            antiguedadMinimaMeses,
            maxCreditosSimultaneos);
        if (admision.EsFallo)
        {
            return admision.Error;
        }

        var creditoProyectado = saldoVigenteCreditosSocio + monto;
        var evaluacionLimites = ValidadorLimites.EvaluarLimitesPrudenciales(
            new ContextoLimitesPrudenciales(
                CreditoSocioProyectado: creditoProyectado,
                ActivosTotales: activosTotales),
            new ParametrosLimitesNormativos(PctCreditoSocio: pctMaxCreditoSocio));

        if (evaluacionLimites.EsFallo)
        {
            return evaluacionLimites.Error;
        }

        if (!evaluacionLimites.Valor.Permitida)
        {
            var bloqueo = evaluacionLimites.Valor.Bloqueo!;
            return Error.Funcional(
                bloqueo.CodigoError ?? ValidadorLimites.CodigoErrorLimiteCreditoSocio,
                bloqueo.Mensaje);
        }

        var pctSobreActivos = Tasa.DeProporcion((decimal)creditoProyectado.Centavos / activosTotales.Centavos);
        if (Math.Abs(pctSobreActivos.Millonesimas) > ProductoCredito.TasaMaximaMillonesimas)
        {
            return Error.Funcional(
                "E-CRE-PCT-ACTIVOS-INVALIDO",
                "El porcentaje de concentración calculado supera el rango admitido.");
        }

        var expedienteRes = ExpedienteCredito.Crear(
            expedienteCreditoId,
            solicitudId,
            ubicacionFisicaExpediente,
            producto.RequisitosDocumentales,
            producto.GarantesRequeridos > 0);
        if (expedienteRes.EsFallo)
        {
            return expedienteRes.Error;
        }

        var solicitudRes = Crear(
            solicitudId,
            socioId,
            producto.ProductoId,
            versionManualId,
            monto,
            plazoMeses,
            destino,
            capacidadPago,
            pctSobreActivos,
            socioEsDignatario,
            expedienteRes.Valor,
            versionPoliticaId);
        if (solicitudRes.EsFallo)
        {
            return solicitudRes.Error;
        }

        var alerta = evaluacionLimites.Valor.Evaluaciones.FirstOrDefault(
            static e => e.Nivel == NivelEvaluacionLimite.AlertaNoventaPorCiento);

        return new SolicitudCreditoPresentada(
            solicitudRes.Valor,
            alerta is not null,
            alerta?.Mensaje);
    }

    /// <summary>Calcula los años completos transcurridos entre <paramref name="desde"/> y <paramref name="hasta"/>.</summary>
    public static int CalcularAniosCompletos(DateOnly desde, DateOnly hasta)
    {
        if (hasta < desde)
        {
            return 0;
        }

        var anios = hasta.Year - desde.Year;
        if (hasta.Month < desde.Month || (hasta.Month == desde.Month && hasta.Day < desde.Day))
        {
            anios--;
        }

        return Math.Max(0, anios);
    }

    /// <summary>Calcula los meses completos transcurridos entre <paramref name="desde"/> y <paramref name="hasta"/>.</summary>
    public static int CalcularMesesCompletos(DateOnly desde, DateOnly hasta)
    {
        if (hasta < desde)
        {
            return 0;
        }

        var meses = ((hasta.Year - desde.Year) * 12) + (hasta.Month - desde.Month);
        if (hasta.Day < desde.Day)
        {
            meses--;
        }

        return Math.Max(0, meses);
    }

    /// <summary>Reconstruye una solicitud existente desde almacenamiento confiable.</summary>
    public static SolicitudCredito Reconstruir(
        Guid solicitudId,
        Guid socioId,
        Guid productoId,
        Guid? versionManualId,
        Dinero monto,
        int plazoMeses,
        string destino,
        Dinero capacidadPago,
        Tasa pctSobreActivos,
        bool socioEsDignatario,
        Guid? resolucionId,
        EstadoSolicitudCredito estado,
        ExpedienteCredito? expediente = null,
        Guid? versionPoliticaId = null,
        Guid? autorizacionExternaId = null) =>
        new(
            solicitudId,
            socioId,
            productoId,
            versionManualId,
            versionPoliticaId,
            monto,
            plazoMeses,
            destino,
            capacidadPago,
            pctSobreActivos,
            socioEsDignatario,
            resolucionId,
            estado,
            expediente,
            autorizacionExternaId);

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
    /// (<c>SolicitudCredito.adjuntarDocumento</c>).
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

    /// <summary>
    /// Registra el análisis de capacidad de pago y transiciona la solicitud a
    /// <see cref="EstadoSolicitudCredito.EnAnalisis"/> verificando la precondición de expediente
    /// <see cref="EstadoExpedienteCredito.Completo"/> (<c>SolicitudCredito.analizar</c>;
    /// ).
    /// </summary>
    public Resultado<AnalisisCredito> Analizar(
        Guid analisisId,
        Tasa tasaNominalAnual,
        MetodoAmortizacion metodoAmortizacion,
        Dinero ingresos,
        Dinero gastos,
        Dinero deudasMensuales,
        int puntajeCaracter,
        int puntajeCapacidad,
        int puntajeCapital,
        int puntajeColateral,
        int puntajeCondiciones,
        Guid analistaId,
        bool socioVinculado,
        Tasa? ratioMaximoEndeudamiento = null,
        int baseDiasAnio = AnalisisCredito.BaseDiasAnioDefecto,
        ConsultaBuroManual? consultaBuro = null)
    {
        if (Estado != EstadoSolicitudCredito.Ingresada)
        {
            return Error.Funcional(
                "E-CRE-SOLICITUD-ESTADO",
                "Solo se puede analizar capacidad de pago de una solicitud en estado INGRESADA.");
        }

        if (Expediente is null || Expediente.Estado != EstadoExpedienteCredito.Completo)
        {
            return Error.Funcional(
                "E-CRE-EXPEDIENTE-INCOMPLETO",
                "El expediente documental debe estar COMPLETO antes de analizar la capacidad de pago.");
        }

        var analisisRes = AnalisisCredito.Crear(
            analisisId,
            SolicitudId,
            Monto,
            PlazoMeses,
            tasaNominalAnual,
            metodoAmortizacion,
            ingresos,
            gastos,
            deudasMensuales,
            puntajeCaracter,
            puntajeCapacidad,
            puntajeCapital,
            puntajeColateral,
            puntajeCondiciones,
            analistaId,
            socioVinculado,
            ratioMaximoEndeudamiento,
            baseDiasAnio,
            consultaBuro);

        if (analisisRes.EsFallo)
        {
            return analisisRes.Error;
        }

        Analisis = analisisRes.Valor;
        Estado = EstadoSolicitudCredito.EnAnalisis;
        return analisisRes.Valor;
    }

    /// <summary>
    /// Registra el desistimiento expreso del socio y transiciona la solicitud a
    /// <see cref="EstadoSolicitudCredito.Desistida"/> tanto antes como durante el análisis
    /// (<c>SolicitudCredito.desistir</c>).
    /// </summary>
    public Resultado<string> Desistir(string motivo)
    {
        if (Estado is not (EstadoSolicitudCredito.Ingresada or EstadoSolicitudCredito.EnAnalisis))
        {
            return Error.Funcional(
                "E-CRE-SOLICITUD-ESTADO",
                "Solo se puede desistir una solicitud en estado INGRESADA o EN_ANALISIS.");
        }

        var motivoLimpio = motivo?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(motivoLimpio) || motivoLimpio.Length > LongitudMaximaMotivoDesistimiento)
        {
            return Error.Funcional(
                "E-CRE-MOTIVO-DESISTIMIENTO",
                $"El motivo del desistimiento es obligatorio y no debe superar los {LongitudMaximaMotivoDesistimiento} caracteres.");
        }

        Estado = EstadoSolicitudCredito.Desistida;
        return motivoLimpio;
    }

    /// <summary>
    /// Indica si el expediente documental asociado se encuentra completo y sin faltantes obligatorios
    /// (<c>SolicitudCredito.expedienteCompleto</c>).
    /// </summary>
    public bool ExpedienteCompleto() =>
        Expediente is not null && Expediente.Estado == EstadoExpedienteCredito.Completo;

    /// <summary>
    /// Determina el nivel de riesgo crediticio aplicable al manual de crédito a partir del análisis
    /// registrado.
    /// </summary>
    public static NivelRiesgoAprobacion DeterminarNivelRiesgo(AnalisisCredito analisis)
    {
        ArgumentNullException.ThrowIfNull(analisis);

        if (analisis.Sobreendeudado || analisis.Recomendacion == RecomendacionAnalisisCredito.Negar)
        {
            return NivelRiesgoAprobacion.Alto;
        }

        if (analisis.SocioVinculado || analisis.Recomendacion == RecomendacionAnalisisCredito.AprobarConCondiciones)
        {
            return NivelRiesgoAprobacion.Medio;
        }

        return NivelRiesgoAprobacion.Bajo;
    }

    /// <summary>
    /// Registra el voto de un vocal del comité verificando estado <c>EN_ANALISIS</c>, expediente completo
    /// y ausencia de conflicto de interés (<c>SolicitudCredito.votar</c>).
    /// </summary>
    public Resultado<AprobacionCredito> Votar(
        Guid aprobacionCreditoId,
        Guid nivelId,
        Guid dignatarioId,
        DecisionVotoComite decision,
        DateTimeOffset fechaUtc,
        bool conflictoInteres,
        Guid? resolucionId = null)
    {
        if (Estado != EstadoSolicitudCredito.EnAnalisis)
        {
            return Error.Funcional(
                "E-CRE-SOLICITUD-ESTADO",
                "Solo se pueden registrar votos de comité para una solicitud en estado EN_ANALISIS.");
        }

        if (!ExpedienteCompleto())
        {
            return Error.Funcional(
                "E-CRE-EXPEDIENTE-INCOMPLETO",
                "Falta al menos un documento en el expediente; complete el expediente antes de resolver en comité.");
        }

        return AprobacionCredito.Crear(
            aprobacionCreditoId,
            SolicitudId,
            nivelId,
            dignatarioId,
            decision,
            fechaUtc,
            conflictoInteres,
            resolucionId);
    }

    /// <summary>
    /// Aprueba la solicitud en comité y transiciona a <see cref="EstadoSolicitudCredito.Aprobada"/>
    /// exigiendo votos favorables suficientes y excepción justificada cuando existe sobreendeudamiento
    /// (<c>SolicitudCredito.aprobar</c>).
    /// </summary>
    public Resultado Aprobar(
        Guid resolucionId,
        int votosFavorables,
        int firmasRequeridas,
        bool socioSobreendeudado,
        ExcepcionCredito? excepcionSobreendeudamiento = null)
    {
        var baseRes = ValidarPrecondicionesResolucion(esAprobacion: true);
        if (baseRes.EsFallo)
        {
            return baseRes.Error;
        }

        if (resolucionId == Guid.Empty)
        {
            return Error.Funcional(
                "E-GOB-RESOLUCION-ID",
                "La aprobación en comité requiere el identificador de la resolución de órgano.");
        }

        if (firmasRequeridas < 1 || votosFavorables < firmasRequeridas)
        {
            return Error.Funcional(
                "E-CRE-FIRMAS-INSUFICIENTES",
                "Los votos favorables no alcanzan las firmas requeridas por el nivel de aprobación.");
        }

        if (socioSobreendeudado && excepcionSobreendeudamiento is null)
        {
            return Error.Funcional(
                "E-CRE-EXCEPCION-REQUERIDA",
                "El socio está sobreendeudado; para aprobar la solicitud el comité debe registrar una excepción con su justificación.");
        }

        if (excepcionSobreendeudamiento is not null && excepcionSobreendeudamiento.SolicitudId != SolicitudId)
        {
            return Error.Funcional(
                "E-CRE-EXCEPCION-INCONSISTENTE",
                "La excepción registrada corresponde a otra solicitud de crédito.");
        }

        ResolucionId = resolucionId;
        Estado = EstadoSolicitudCredito.Aprobada;
        return Resultado.Exito();
    }

    /// <summary>
    /// Aprueba la solicitud respaldada por una autorización externa registrada en
    /// <c>aut_referencia_autorizacion</c>, exigiendo exactamente las mismas invariantes
    /// de estado (<c>EN_ANALISIS</c>), expediente completo y control de sobreendeudamiento
    /// que la aprobación interna.
    /// </summary>
    public Resultado AprobarConAutorizacionExterna(
        Guid autorizacionId,
        bool socioSobreendeudado,
        string? observacion = null)
    {
        var baseRes = ValidarPrecondicionesResolucion(esAprobacion: true);
        if (baseRes.EsFallo)
        {
            return baseRes.Error;
        }

        if (autorizacionId == Guid.Empty)
        {
            return Error.Funcional(
                "E-AUT-ID",
                "El identificador de la autorización externa es obligatorio.");
        }

        var observacionLimpia = string.IsNullOrWhiteSpace(observacion) ? null : observacion.Trim();
        if (observacionLimpia is not null && observacionLimpia.Length > 500)
        {
            return Error.Funcional(
                "E-CRE-OBSERVACION-LARGA",
                "La observación de la resolución no debe superar los 500 caracteres.");
        }

        if (socioSobreendeudado && (observacionLimpia is null || observacionLimpia.Length < 10))
        {
            return Error.Funcional(
                "E-CRE-EXCEPCION-REQUERIDA",
                "El socio está sobreendeudado; para aprobar la solicitud con autorización externa debe registrar una justificación sustantiva de al menos 10 caracteres.");
        }

        AutorizacionExternaId = autorizacionId;
        Estado = EstadoSolicitudCredito.Aprobada;
        return Resultado.Exito();
    }

    /// <summary>
    /// Niega la solicitud respaldada por una autorización externa registrada en
    /// <c>aut_referencia_autorizacion</c>, exigiendo estado <c>EN_ANALISIS</c> y expediente completo.
    /// </summary>
    public Resultado<string?> NegarConAutorizacionExterna(Guid autorizacionId, string? observacion = null)
    {
        var baseRes = ValidarPrecondicionesResolucion(esAprobacion: false);
        if (baseRes.EsFallo)
        {
            return baseRes.Error;
        }

        if (autorizacionId == Guid.Empty)
        {
            return Error.Funcional(
                "E-AUT-ID",
                "El identificador de la autorización externa es obligatorio.");
        }

        var observacionLimpia = string.IsNullOrWhiteSpace(observacion) ? null : observacion.Trim();
        if (observacionLimpia is not null && observacionLimpia.Length > 500)
        {
            return Error.Funcional(
                "E-CRE-MOTIVO-NEGACION",
                "La observación de la negativa no debe superar los 500 caracteres.");
        }

        AutorizacionExternaId = autorizacionId;
        Estado = EstadoSolicitudCredito.Negada;
        return Resultado<string?>.Exito(observacionLimpia);
    }

    private Resultado ValidarPrecondicionesResolucion(bool esAprobacion)
    {
        if (Estado != EstadoSolicitudCredito.EnAnalisis)
        {
            return Error.Funcional(
                "E-CRE-SOLICITUD-ESTADO",
                esAprobacion
                    ? "Solo se puede aprobar una solicitud de crédito en estado EN_ANALISIS."
                    : "Solo se puede negar una solicitud de crédito en estado EN_ANALISIS.");
        }

        if (!ExpedienteCompleto())
        {
            return Error.Funcional(
                "E-CRE-EXPEDIENTE-INCOMPLETO",
                esAprobacion
                    ? "Falta al menos un documento en el expediente; no se puede aprobar la solicitud."
                    : "Falta al menos un documento en el expediente; no se puede resolver la solicitud.");
        }

        return Resultado.Exito();
    }

    /// <summary>
    /// Niega la solicitud en comité y transiciona a <see cref="EstadoSolicitudCredito.Negada"/>
    /// registrando el motivo de negación y la resolución de sesión
    /// (<c>SolicitudCredito.negar</c>).
    /// </summary>
    public Resultado<string> Negar(Guid resolucionId, string motivo)
    {
        if (Estado != EstadoSolicitudCredito.EnAnalisis)
        {
            return Error.Funcional(
                "E-CRE-SOLICITUD-ESTADO",
                "Solo se puede negar una solicitud de crédito en estado EN_ANALISIS.");
        }

        if (!ExpedienteCompleto())
        {
            return Error.Funcional(
                "E-CRE-EXPEDIENTE-INCOMPLETO",
                "Falta al menos un documento en el expediente; no se puede resolver la solicitud.");
        }

        if (resolucionId == Guid.Empty)
        {
            return Error.Funcional(
                "E-GOB-RESOLUCION-ID",
                "La negación en comité requiere el identificador de la resolución de órgano.");
        }

        var motivoLimpio = motivo?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(motivoLimpio) || motivoLimpio.Length > LongitudMaximaMotivoNegacion)
        {
            return Error.Funcional(
                "E-CRE-MOTIVO-NEGACION",
                $"El motivo de negación es obligatorio y no debe superar los {LongitudMaximaMotivoNegacion} caracteres.");
        }

        ResolucionId = resolucionId;
        Estado = EstadoSolicitudCredito.Negada;
        return motivoLimpio;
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
