using SICAFIN.Dominio.Comun;

using SICAFIN.Dominio.Credito;

using SICAFIN.Dominio.Productos;


namespace SICAFIN.Dominio.Cobranza;

/// <summary>Etapas permitidas por <c>cre_gestion_cobranza.etapa</c> (<c>SCRUM-94 / CU-D6.1</c>).</summary>
public enum EtapaCobranza
{
    Preventiva,
    Extrajudicial,
    Judicial,
}

/// <summary>Medios permitidos por <c>cre_gestion_cobranza.medio</c> (<c>SCRUM-94 / CU-D6.1</c>).</summary>
public enum MedioCobranza
{
    RecordatorioPrevio,
    Llamada,
    Visita,
    NotificacionGarante,
    Demanda,
}

/// <summary>Resultados permitidos por <c>cre_gestion_cobranza.resultado</c> (<c>SCRUM-94 / CU-D6.1</c>).</summary>
public enum ResultadoCobranza
{
    Contactado,
    CompromisoPago,
    Pago,
    SinContacto,
    Negativa,
}

/// <summary>Tipos de período de gracia permitidos por <c>cre_credito_alivio.periodo_gracia</c> (Tabla 69 SEPS).</summary>
public enum PeriodoGraciaAlivio
{
    /// <summary>Gracia solo de capital (<c>K</c>).</summary>
    Capital,

    /// <summary>Gracia solo de interés (<c>I</c>).</summary>
    Interes,

    /// <summary>Gracia de capital e interés (<c>KI</c>).</summary>
    CapitalEInteres,

    /// <summary>Sin período de gracia (<c>N</c>).</summary>
    Ninguno,
}

/// <summary>Opciones de recálculo permitidas por <c>cre_cancelacion_anticipada.recalculo</c> (<c>SCRUM-95 / CU-D6.2</c>).</summary>
public enum TipoRecalculoPrecancelacion
{
    ReducePlazo,
    ReduceCuota,
}

/// <summary>
/// Gestión de cobranza registrada en el historial de un crédito (<c>cre_gestion_cobranza</c>;
/// <c>SCRUM-94 / CU-D6.1</c>). Nunca cobra cargos por notificación al socio (<c>DEC-43</c>).
/// </summary>
public sealed class GestionCobranza
{
    public const int LongitudMaximaNumeroJuicio = 30;
    public const int LongitudMaximaAbogado = 200;

    private GestionCobranza(
        Guid gestionId,
        Guid creditoId,
        EtapaCobranza etapa,
        DateOnly fecha,
        MedioCobranza medio,
        ResultadoCobranza resultado,
        DateOnly? compromisoPago,
        string? numeroJuicio,
        Guid gestorId,
        string? abogadoPatrocinador,
        Guid? archivoRespaldoId)
    {
        GestionId = gestionId;
        CreditoId = creditoId;
        Etapa = etapa;
        Fecha = fecha;
        Medio = medio;
        Resultado = resultado;
        CompromisoPago = compromisoPago;
        NumeroJuicio = numeroJuicio;
        GestorId = gestorId;
        AbogadoPatrocinador = abogadoPatrocinador;
        ArchivoRespaldoId = archivoRespaldoId;
    }

    public Guid GestionId { get; }
    public Guid CreditoId { get; }
    public EtapaCobranza Etapa { get; }
    public DateOnly Fecha { get; }
    public MedioCobranza Medio { get; }
    public ResultadoCobranza Resultado { get; }
    public DateOnly? CompromisoPago { get; }
    public string? NumeroJuicio { get; }
    public Guid GestorId { get; }
    public string? AbogadoPatrocinador { get; }
    public Guid? ArchivoRespaldoId { get; }

    /// <summary>Determina la etapa de cobranza sugerida según los días de mora y el parámetro vigente <c>DIAS_MORA_JUDICIAL</c>.</summary>
    public static EtapaCobranza DeterminarEtapaSugerida(int diasMora, int diasMoraJudicial)
    {
        if (diasMora <= 0)
        {
            return EtapaCobranza.Preventiva;
        }

        return diasMora >= diasMoraJudicial
            ? EtapaCobranza.Judicial
            : EtapaCobranza.Extrajudicial;
    }

    /// <summary>
    /// Crea y valida una gestión de cobranza garantizando ausencia de cargos por notificación,
    /// requisitos de etapa judicial (<c>CA-3</c>, <c>CA-4</c>) y respaldo en prórrogas/justificaciones (<c>CA-5</c>).
    /// </summary>
    public static Resultado<GestionCobranza> Registrar(
        Guid gestionId,
        Guid creditoId,
        EtapaCobranza etapa,
        DateOnly fecha,
        MedioCobranza medio,
        ResultadoCobranza resultado,
        Guid gestorId,
        int diasMoraCredito,
        int diasMoraJudicialVigente,
        DateOnly? compromisoPago = null,
        string? numeroJuicio = null,
        string? abogadoPatrocinador = null,
        bool esProrrogaOJustificacion = false,
        Guid? archivoRespaldoId = null,
        Dinero? cargoNotificacionIntentado = null)
    {
        if (gestionId == Guid.Empty || creditoId == Guid.Empty || gestorId == Guid.Empty)
        {
            return Error.Funcional(
                "E-CRE-COB-ID",
                "La gestión de cobranza requiere identificadores válidos de gestión, crédito y gestor.");
        }

        if (fecha == default)
        {
            return Error.Funcional(
                "E-CRE-COB-FECHA",
                "La fecha de la gestión de cobranza es obligatoria.");
        }

        if (diasMoraJudicialVigente <= 0)
        {
            return Error.Tecnico(
                "E-REG-PARAMETRO-MORA-JUDICIAL",
                "El parámetro vigente DIAS_MORA_JUDICIAL debe ser mayor que cero.");
        }

        if (cargoNotificacionIntentado is { Centavos: > 0 })
        {
            return Error.Funcional(
                "E-CRE-COB-CARGO-NO-PERMITIDO",
                "La gestión y notificación de cobranza no admite cargos ni costos adicionales para el socio.");
        }

        if (resultado == ResultadoCobranza.CompromisoPago)
        {
            if (!compromisoPago.HasValue || compromisoPago.Value < fecha)
            {
                return Error.Funcional(
                    "E-CRE-COB-COMPROMISO",
                    "El compromiso de pago requiere una fecha igual o posterior a la fecha de la gestión.");
            }
        }
        else if (compromisoPago.HasValue && compromisoPago.Value < fecha)
        {
            return Error.Funcional(
                "E-CRE-COB-COMPROMISO",
                "La fecha de compromiso de pago no puede ser anterior a la fecha de la gestión.");
        }

        string? numeroJuicioLimpio = string.IsNullOrWhiteSpace(numeroJuicio) ? null : numeroJuicio.Trim();
        string? abogadoLimpio = string.IsNullOrWhiteSpace(abogadoPatrocinador) ? null : abogadoPatrocinador.Trim();

        if (numeroJuicioLimpio is not null && numeroJuicioLimpio.Length > LongitudMaximaNumeroJuicio)
        {
            return Error.Funcional(
                "E-CRE-COB-JUICIO-LARGO",
                $"El número de juicio no puede superar {LongitudMaximaNumeroJuicio} caracteres.");
        }

        if (abogadoLimpio is not null && abogadoLimpio.Length > LongitudMaximaAbogado)
        {
            return Error.Funcional(
                "E-CRE-COB-ABOGADO-LARGO",
                $"El nombre del abogado patrocinador no puede superar {LongitudMaximaAbogado} caracteres.");
        }

        if (etapa == EtapaCobranza.Judicial)
        {
            if (diasMoraCredito < diasMoraJudicialVigente)
            {
                return Error.Funcional(
                    "E-CRE-COB-MORA-JUDICIAL",
                    $"El pase a etapa judicial requiere al menos {diasMoraJudicialVigente} días de mora vigentes; el crédito registra {diasMoraCredito} días.");
            }

            if (string.IsNullOrEmpty(numeroJuicioLimpio))
            {
                return Error.Funcional(
                    "E-CRE-COB-JUICIO-REQUERIDO",
                    "La gestión en etapa judicial exige el número de juicio.");
            }

            if (string.IsNullOrEmpty(abogadoLimpio))
            {
                return Error.Funcional(
                    "E-CRE-COB-ABOGADO-REQUERIDO",
                    "La gestión en etapa judicial exige registrar el abogado patrocinador.");
            }
        }

        if (esProrrogaOJustificacion && (archivoRespaldoId is null || archivoRespaldoId == Guid.Empty))
        {
            return Error.Funcional(
                "E-CRE-COB-RESPALDO-REQUERIDO",
                "Una prórroga o justificación de mora requiere archivar su respaldo documental en el expediente.");
        }

        return new GestionCobranza(
            gestionId,
            creditoId,
            etapa,
            fecha,
            medio,
            resultado,
            compromisoPago,
            numeroJuicioLimpio,
            gestorId,
            abogadoLimpio,
            archivoRespaldoId);
    }

    /// <summary>Reconstruye una gestión de cobranza desde persistencia confiable.</summary>
    public static GestionCobranza Reconstruir(
        Guid gestionId,
        Guid creditoId,
        EtapaCobranza etapa,
        DateOnly fecha,
        MedioCobranza medio,
        ResultadoCobranza resultado,
        DateOnly? compromisoPago,
        string? numeroJuicio,
        Guid gestorId) =>
        new(
            gestionId,
            creditoId,
            etapa,
            fecha,
            medio,
            resultado,
            compromisoPago,
            numeroJuicio,
            gestorId,
            abogadoPatrocinador: null,
            archivoRespaldoId: null);

    public string EtapaComoTexto() => Etapa switch
    {
        EtapaCobranza.Preventiva => "PREVENTIVA",
        EtapaCobranza.Extrajudicial => "EXTRAJUDICIAL",
        EtapaCobranza.Judicial => "JUDICIAL",
        _ => throw new InvalidOperationException("Etapa de cobranza no soportada."),
    };

    public string MedioComoTexto() => Medio switch
    {
        MedioCobranza.RecordatorioPrevio => "RECORDATORIO_PREVIO",
        MedioCobranza.Llamada => "LLAMADA",
        MedioCobranza.Visita => "VISITA",
        MedioCobranza.NotificacionGarante => "NOTIFICACION_GARANTE",
        MedioCobranza.Demanda => "DEMANDA",
        _ => throw new InvalidOperationException("Medio de cobranza no soportado."),
    };

    public string ResultadoComoTexto() => Resultado switch
    {
        ResultadoCobranza.Contactado => "CONTACTADO",
        ResultadoCobranza.CompromisoPago => "COMPROMISO_PAGO",
        ResultadoCobranza.Pago => "PAGO",
        ResultadoCobranza.SinContacto => "SIN_CONTACTO",
        ResultadoCobranza.Negativa => "NEGATIVA",
        _ => throw new InvalidOperationException("Resultado de cobranza no soportado."),
    };

    public static Resultado<EtapaCobranza> ParsearEtapa(string? valor) =>
        (valor?.Trim().ToUpperInvariant()) switch
        {
            "PREVENTIVA" => EtapaCobranza.Preventiva,
            "EXTRAJUDICIAL" => EtapaCobranza.Extrajudicial,
            "JUDICIAL" => EtapaCobranza.Judicial,
            _ => Error.Funcional("E-CRE-COB-ETAPA", "La etapa de cobranza debe ser PREVENTIVA, EXTRAJUDICIAL o JUDICIAL."),
        };

    public static Resultado<MedioCobranza> ParsearMedio(string? valor) =>
        (valor?.Trim().ToUpperInvariant()) switch
        {
            "RECORDATORIO_PREVIO" => MedioCobranza.RecordatorioPrevio,
            "LLAMADA" => MedioCobranza.Llamada,
            "VISITA" => MedioCobranza.Visita,
            "NOTIFICACION_GARANTE" => MedioCobranza.NotificacionGarante,
            "DEMANDA" => MedioCobranza.Demanda,
            _ => Error.Funcional("E-CRE-COB-MEDIO", "El medio de cobranza no es válido."),
        };

    public static Resultado<ResultadoCobranza> ParsearResultado(string? valor) =>
        (valor?.Trim().ToUpperInvariant()) switch
        {
            "CONTACTADO" => ResultadoCobranza.Contactado,
            "COMPROMISO_PAGO" => ResultadoCobranza.CompromisoPago,
            "PAGO" => ResultadoCobranza.Pago,
            "SIN_CONTACTO" => ResultadoCobranza.SinContacto,
            "NEGATIVA" => ResultadoCobranza.Negativa,
            _ => Error.Funcional("E-CRE-COB-RESULTADO", "El resultado de cobranza no es válido."),
        };
}

/// <summary>Cuota con fecha de vencimiento trasladada por diferimiento extraordinario (<c>JPRFM-2026-051-F</c>).</summary>
public sealed record CuotaDiferida(Guid CuotaId, int Numero, DateOnly VencimientoAnterior, DateOnly NuevoVencimiento);

/// <summary>
/// Registro de diferimiento extraordinario o medida de alivio aplicada a un crédito
/// (<c>cre_credito_alivio</c>; <c>JPRFM-2026-051-F</c> Arts. 4 a 7, <c>DEC-71</c>, <c>SCRUM-94 CA-2</c>).
/// </summary>
public sealed class AlivioDiferimientoCredito
{
    /// <summary>Tope legal máximo de diferimiento extraordinario en días calendario (<c>JPRFM-2026-051-F</c>).</summary>
    public const int DiasMaximoDiferimientoExtraordinario = 90;

    private AlivioDiferimientoCredito(
        Guid creditoId,
        Guid medidaId,
        PeriodoGraciaAlivio periodoGracia,
        int numeroPeriodosGracia,
        int diasDiferimiento,
        Dinero condonacionInteres,
        Dinero condonacionMora,
        Dinero condonacionGastosLegales,
        Dinero condonacionDemandaJudicial,
        Guid resolucionId,
        Guid archivoId,
        IReadOnlyList<CuotaDiferida> cuotasDiferidas,
        DateOnly nuevaFechaVencimientoCredito)
    {
        CreditoId = creditoId;
        MedidaId = medidaId;
        PeriodoGracia = periodoGracia;
        NumeroPeriodosGracia = numeroPeriodosGracia;
        DiasDiferimiento = diasDiferimiento;
        CondonacionInteres = condonacionInteres;
        CondonacionMora = condonacionMora;
        CondonacionGastosLegales = condonacionGastosLegales;
        CondonacionDemandaJudicial = condonacionDemandaJudicial;
        ResolucionId = resolucionId;
        ArchivoId = archivoId;
        CuotasDiferidas = cuotasDiferidas;
        NuevaFechaVencimientoCredito = nuevaFechaVencimientoCredito;
    }

    public Guid CreditoId { get; }
    public Guid MedidaId { get; }
    public PeriodoGraciaAlivio PeriodoGracia { get; }
    public int NumeroPeriodosGracia { get; }
    public int DiasDiferimiento { get; }
    public Dinero CondonacionInteres { get; }
    public Dinero CondonacionMora { get; }
    public Dinero CondonacionGastosLegales { get; }
    public Dinero CondonacionDemandaJudicial { get; }
    public Guid ResolucionId { get; }
    public Guid ArchivoId { get; }
    public IReadOnlyList<CuotaDiferida> CuotasDiferidas { get; }
    public DateOnly NuevaFechaVencimientoCredito { get; }

    /// <summary>
    /// Valida y calcula la reprogramación manual por diferimiento extraordinario (<c>JPRFM-2026-051-F</c>):
    /// hasta 90 días, una sola vez por deudor, cuotas trasladadas al final sin interés ordinario, mora ni cargos
    /// adicionales durante el período, preservando calificación y provisiones.
    /// </summary>
    public static Resultado<AlivioDiferimientoCredito> AplicarDiferimientoExtraordinario(
        Dominio.Credito.Credito credito,
        MedidaAlivio medida,
        DateOnly fechaOperativa,
        int diasDiferimiento,
        Guid resolucionId,
        Guid archivoEvidenciaId,
        bool deudorTieneDiferimientoPrevio,
        bool evaluacionAfectacionRealizada,
        bool tablaInformadaAlDeudor,
        bool aceptacionEscritaDeudor,
        PeriodoGraciaAlivio periodoGracia = PeriodoGraciaAlivio.CapitalEInteres)
    {
        ArgumentNullException.ThrowIfNull(credito);
        ArgumentNullException.ThrowIfNull(medida);

        if (credito.Estado != EstadoCredito.Vigente)
        {
            return Error.Funcional(
                "E-CRE-ALIVIO-ESTADO",
                "Solo un crédito en estado VIGENTE puede recibir diferimiento extraordinario.");
        }

        if (fechaOperativa < medida.AplicableDesde
            || (medida.AplicableHasta is { } hasta && fechaOperativa > hasta))
        {
            return Error.Funcional(
                "E-CRE-ALIVIO-MEDIDA-NO-VIGENTE",
                "La medida de alivio seleccionada no se encuentra vigente para la fecha operativa actual.");
        }

        if (diasDiferimiento <= 0 || diasDiferimiento > DiasMaximoDiferimientoExtraordinario)
        {
            return Error.Funcional(
                "E-CRE-ALIVIO-MAX-90-DIAS",
                $"El diferimiento extraordinario debe estar entre 1 y {DiasMaximoDiferimientoExtraordinario} días (JPRFM-2026-051-F).");
        }

        if (deudorTieneDiferimientoPrevio)
        {
            return Error.Funcional(
                "E-CRE-ALIVIO-UNICO-POR-DEUDOR",
                "El deudor ya registra un diferimiento extraordinario; la norma permite aplicarlo una sola vez por deudor.");
        }

        if (resolucionId == Guid.Empty)
        {
            return Error.Funcional(
                "E-CRE-ALIVIO-RESOLUCION",
                "El diferimiento extraordinario requiere la resolución del órgano competente.");
        }

        if (archivoEvidenciaId == Guid.Empty)
        {
            return Error.Funcional(
                "E-CRE-ALIVIO-EVIDENCIA",
                "El diferimiento extraordinario requiere archivar la evidencia documental en el expediente.");
        }

        if (!evaluacionAfectacionRealizada || !tablaInformadaAlDeudor || !aceptacionEscritaDeudor)
        {
            return Error.Funcional(
                "E-CRE-ALIVIO-REQUISITOS",
                "Para diferir el crédito se exige evaluación de afectación, tabla informada y aceptación escrita del deudor.");
        }

        var cuotasPendientes = credito.Cuotas
            .Where(static c => c.Estado != EstadoCuotaCredito.Pagada)
            .OrderBy(static c => c.Numero)
            .ToArray();

        if (cuotasPendientes.Length == 0)
        {
            return Error.Funcional(
                "E-CRE-ALIVIO-SIN-CUOTAS",
                "El crédito no tiene cuotas pendientes por diferir.");
        }

        var cuotasDiferidas = new List<CuotaDiferida>(cuotasPendientes.Length);
        var nuevaFechaVencimiento = credito.FechaVencimiento;

        foreach (var cuota in cuotasPendientes)
        {
            var nuevoVencimiento = cuota.Vencimiento.AddDays(diasDiferimiento);
            if (nuevoVencimiento > nuevaFechaVencimiento)
            {
                nuevaFechaVencimiento = nuevoVencimiento;
            }

            cuotasDiferidas.Add(new CuotaDiferida(
                cuota.CuotaId,
                cuota.Numero,
                cuota.Vencimiento,
                nuevoVencimiento));
        }

        var limiteTreintaAnios = credito.FechaConcesion.AddYears(30);
        if (nuevaFechaVencimiento > limiteTreintaAnios)
        {
            return Error.Funcional(
                "E-CRE-ALIVIO-PLAZO-MAXIMO",
                "El traslado de cuotas supera el plazo máximo permitido de 30 años desde la concesión.");
        }

        if (!Enum.IsDefined(periodoGracia))
        {
            return Error.Funcional(
                "E-CRE-ALIVIO-GRACIA",
                "La modalidad de período de gracia indicada para el alivio financiero no es válida.");
        }

        var periodosGracia = periodoGracia == PeriodoGraciaAlivio.Ninguno
            ? 0
            : Math.Max(1, (int)Math.Ceiling(diasDiferimiento / 30.0));

        return new AlivioDiferimientoCredito(
            credito.CreditoId,
            medida.MedidaId,
            periodoGracia,
            periodosGracia,
            diasDiferimiento,
            Dinero.Cero,
            Dinero.Cero,
            Dinero.Cero,
            Dinero.Cero,
            resolucionId,
            archivoEvidenciaId,
            cuotasDiferidas,
            nuevaFechaVencimiento);
    }

    public string PeriodoGraciaComoTexto() => PeriodoGracia switch
    {
        PeriodoGraciaAlivio.Capital => "K",
        PeriodoGraciaAlivio.Interes => "I",
        PeriodoGraciaAlivio.CapitalEInteres => "KI",
        PeriodoGraciaAlivio.Ninguno => "N",
        _ => throw new InvalidOperationException("Período de gracia no soportado."),
    };
}

/// <summary>Cuota resultante tras recalcular la tabla en una precancelación (<c>SCRUM-95 / CU-D6.2</c>).</summary>
public sealed record CuotaRecalculadaPrecancelacion(
    Guid CuotaId,
    int Numero,
    DateOnly Vencimiento,
    Dinero Capital,
    Dinero Interes,
    Dinero CapitalPagado,
    Dinero InteresPagado,
    EstadoCuotaCredito Estado);

/// <summary>Resultado de simular o ejecutar una precancelación total o parcial sin penalidad (<c>SCRUM-95</c>).</summary>
public sealed record ResultadoCalculoPrecancelacion(
    bool EsTotal,
    TipoRecalculoPrecancelacion Recalculo,
    Dinero CapitalPendienteAnterior,
    Dinero CapitalAbonado,
    Dinero CapitalPendienteResultante,
    Dinero InteresDevengadoAlCorte,
    Dinero MoraPendiente,
    Dinero Penalidad,
    Dinero TotalAPagar,
    int CuotasPendientesAnteriores,
    int CuotasPendientesResultantes,
    DateOnly NuevaFechaVencimiento,
    IReadOnlyList<CuotaRecalculadaPrecancelacion> CuotasActualizadas);

/// <summary>
/// Registro y reglas de negocio de precancelación total o parcial de crédito
/// (<c>cre_cancelacion_anticipada</c>; <c>SCRUM-95 / CU-D6.2</c>).
/// La legislación ecuatoriana (COMYF / JPRF) prohíbe cobrar penalidad por precancelación.
/// </summary>
public sealed class CancelacionAnticipada
{
    private CancelacionAnticipada(
        Guid precancelacionId,
        Guid creditoId,
        DateOnly fecha,
        Dinero capitalPagado,
        bool total,
        TipoRecalculoPrecancelacion recalculo)
    {
        PrecancelacionId = precancelacionId;
        CreditoId = creditoId;
        Fecha = fecha;
        CapitalPagado = capitalPagado;
        Total = total;
        Recalculo = recalculo;
    }

    public Guid PrecancelacionId { get; }
    public Guid CreditoId { get; }
    public DateOnly Fecha { get; }
    public Dinero CapitalPagado { get; }
    public bool Total { get; }
    public TipoRecalculoPrecancelacion Recalculo { get; }

    public static Resultado<CancelacionAnticipada> Crear(
        Guid precancelacionId,
        Guid creditoId,
        DateOnly fecha,
        Dinero capitalPagado,
        bool total,
        TipoRecalculoPrecancelacion recalculo)
    {
        if (precancelacionId == Guid.Empty || creditoId == Guid.Empty)
        {
            return Error.Funcional(
                "E-CRE-PRECANCEL-ID",
                "La precancelación requiere identificadores válidos de precancelación y crédito.");
        }

        if (fecha == default)
        {
            return Error.Funcional(
                "E-CRE-PRECANCEL-FECHA",
                "La fecha de la precancelación es obligatoria.");
        }

        if (capitalPagado.Centavos <= 0)
        {
            return Error.Funcional(
                "E-CRE-PRECANCEL-CAPITAL",
                "El capital abonado en la precancelación debe ser mayor que cero.");
        }

        return new CancelacionAnticipada(precancelacionId, creditoId, fecha, capitalPagado, total, recalculo);
    }

    /// <summary>
    /// Calcula la liquidación de precancelación total o parcial sin penalidad (<c>Penalidad = 0</c>)
    /// y proyecta el recálculo de cuotas pendientes (<c>REDUCE_PLAZO</c> o <c>REDUCE_CUOTA</c>).
    /// </summary>
    public static Resultado<ResultadoCalculoPrecancelacion> Calcular(
        Dominio.Credito.Credito credito,
        DateOnly fechaCorte,
        bool total,
        TipoRecalculoPrecancelacion recalculo,
        Dinero? abonoCapitalSolicitado,
        IReadOnlyList<CargoCredito> cargosMoraVigentes,
        int baseDiasAnio,
        MetodoAmortizacion? metodoAmortizacion = null)
    {
        ArgumentNullException.ThrowIfNull(credito);
        ArgumentNullException.ThrowIfNull(cargosMoraVigentes);

        if (credito.Estado != EstadoCredito.Vigente)
        {
            return Error.Funcional(
                "E-CRE-ESTADO-PRECANCELACION",
                "Solo un crédito en estado VIGENTE puede simularse o precancelarse.");
        }

        if (baseDiasAnio <= 0)
        {
            return Error.Tecnico(
                "E-REG-BASE-DIAS",
                "El parámetro vigente BASE_DIAS_ANIO debe ser mayor que cero.");
        }

        var cuotasPendientes = credito.Cuotas
            .Where(static c => c.Estado != EstadoCuotaCredito.Pagada)
            .OrderBy(static c => c.Numero)
            .ToArray();

        if (cuotasPendientes.Length == 0 || credito.SaldoCapital.Centavos <= 0)
        {
            return Error.Funcional(
                "E-CRE-SIN-SALDO-PENDIENTE",
                "El crédito no registra capital pendiente para precancelar.");
        }

        var capitalPendienteAnterior = credito.SaldoCapital;
        var moraPendienteCentavos = cargosMoraVigentes.Sum(static c => c.SaldoPendiente.Centavos);

        // Interés devengado al corte: interés pendiente en cuotas vencidas a la fecha más interés devengado en curso.
        var interesCuotasVencidas = cuotasPendientes
            .Where(c => c.Vencimiento <= fechaCorte)
            .Sum(static c => c.InteresPendiente.Centavos);
        var interesDevengadoCentavos = checked(interesCuotasVencidas + credito.InteresDevengado.Centavos);

        long capitalAbonadoCentavos;
        if (total)
        {
            capitalAbonadoCentavos = capitalPendienteAnterior.Centavos;
        }
        else
        {
            if (abonoCapitalSolicitado is not { Centavos: > 0 } abono)
            {
                return Error.Funcional(
                    "E-CRE-PRECANCEL-MONTO",
                    "En una precancelación parcial debe indicar un abono a capital mayor que cero.");
            }

            if (abono.Centavos >= capitalPendienteAnterior.Centavos)
            {
                return Error.Funcional(
                    "E-CRE-PRECANCEL-PARCIAL-EXCEDE",
                    "El abono extraordinario iguala o supera el saldo de capital; seleccione precancelación total.");
            }

            capitalAbonadoCentavos = abono.Centavos;
        }

        var capitalRestanteCentavos = checked(capitalPendienteAnterior.Centavos - capitalAbonadoCentavos);
        var totalAPagarCentavos = checked(capitalAbonadoCentavos + interesDevengadoCentavos + moraPendienteCentavos);

        var cuotasActualizadas = new List<CuotaRecalculadaPrecancelacion>(cuotasPendientes.Length);
        DateOnly nuevaFechaVencimiento = credito.FechaVencimiento;
        int cuotasRestantes;

        if (total)
        {
            long interesRestantePorAsignar = interesDevengadoCentavos;
            foreach (var cuota in cuotasPendientes)
            {
                var interesAsignado = Math.Min(cuota.InteresPendiente.Centavos, interesRestantePorAsignar);
                interesRestantePorAsignar -= interesAsignado;

                cuotasActualizadas.Add(new CuotaRecalculadaPrecancelacion(
                    cuota.CuotaId,
                    cuota.Numero,
                    cuota.Vencimiento,
                    cuota.Capital,
                    Dinero.DeCentavos(checked(cuota.InteresPagado.Centavos + interesAsignado)),
                    cuota.Capital,
                    Dinero.DeCentavos(checked(cuota.InteresPagado.Centavos + interesAsignado)),
                    EstadoCuotaCredito.Pagada));
            }

            cuotasRestantes = 0;
        }
        else
        {
            // Precancelación parcial: recalcula cuotas futuras sobre el nuevo saldo de capital.
            var fechaPrimerVencimiento = cuotasPendientes[0].Vencimiento > fechaCorte
                ? cuotasPendientes[0].Vencimiento
                : fechaCorte.AddMonths(1);

            var metodoEfectivo = metodoAmortizacion ?? InferirMetodoAmortizacion(credito.Cuotas);
            var nuevoNumeroCuotas = cuotasPendientes.Length;
            if (recalculo == TipoRecalculoPrecancelacion.ReducePlazo && cuotasPendientes.Length > 1)
            {
                nuevoNumeroCuotas = CalcularNumeroCuotasExacto(
                    credito.CreditoId,
                    metodoEfectivo,
                    cuotasPendientes,
                    Dinero.DeCentavos(capitalRestanteCentavos),
                    credito.TasaNominalAnual,
                    baseDiasAnio,
                    fechaCorte,
                    fechaPrimerVencimiento);
            }

            var tablaRes = TablaAmortizacion.Generar(
                credito.CreditoId,
                metodoEfectivo,
                Dinero.DeCentavos(capitalRestanteCentavos),
                nuevoNumeroCuotas,
                credito.TasaNominalAnual,
                baseDiasAnio,
                fechaCorte,
                fechaPrimerVencimiento,
                retencionesIniciales: null);

            if (tablaRes.EsFallo)
            {
                return tablaRes.Error;
            }

            var nuevasCuotas = tablaRes.Valor.Cuotas;
            for (var i = 0; i < cuotasPendientes.Length; i++)
            {
                var original = cuotasPendientes[i];
                if (i < nuevasCuotas.Count)
                {
                    var nueva = nuevasCuotas[i];
                    cuotasActualizadas.Add(new CuotaRecalculadaPrecancelacion(
                        original.CuotaId,
                        original.Numero,
                        nueva.Vencimiento,
                        nueva.Capital,
                        nueva.Interes,
                        Dinero.Cero,
                        Dinero.Cero,
                        EstadoCuotaCredito.Pendiente));
                    nuevaFechaVencimiento = nueva.Vencimiento;
                }
                else
                {
                    // Cuotas eliminadas por reducción de plazo quedan en cero y PAGADA (sin DELETE físico).
                    cuotasActualizadas.Add(new CuotaRecalculadaPrecancelacion(
                        original.CuotaId,
                        original.Numero,
                        original.Vencimiento,
                        Dinero.Cero,
                        Dinero.Cero,
                        Dinero.Cero,
                        Dinero.Cero,
                        EstadoCuotaCredito.Pagada));
                }
            }

            cuotasRestantes = nuevasCuotas.Count;
        }

        return new ResultadoCalculoPrecancelacion(
            total,
            recalculo,
            capitalPendienteAnterior,
            Dinero.DeCentavos(capitalAbonadoCentavos),
            Dinero.DeCentavos(capitalRestanteCentavos),
            Dinero.DeCentavos(interesDevengadoCentavos),
            Dinero.DeCentavos(moraPendienteCentavos),
            Dinero.Cero,
            Dinero.DeCentavos(totalAPagarCentavos),
            cuotasPendientes.Length,
            cuotasRestantes,
            nuevaFechaVencimiento,
            cuotasActualizadas);
    }

    public string RecalculoComoTexto() => Recalculo switch
    {
        TipoRecalculoPrecancelacion.ReducePlazo => "REDUCE_PLAZO",
        TipoRecalculoPrecancelacion.ReduceCuota => "REDUCE_CUOTA",
        _ => throw new InvalidOperationException("Tipo de recálculo no soportado."),
    };

    public static Resultado<TipoRecalculoPrecancelacion> ParsearRecalculo(string? valor) =>
        string.IsNullOrWhiteSpace(valor)
            ? TipoRecalculoPrecancelacion.ReducePlazo
            : (valor.Trim().ToUpperInvariant()) switch
            {
                "REDUCE_PLAZO" => TipoRecalculoPrecancelacion.ReducePlazo,
                "REDUCE_CUOTA" => TipoRecalculoPrecancelacion.ReduceCuota,
                _ => Error.Funcional(
                    "E-CRE-PRECANCEL-RECALCULO",
                    "El tipo de recálculo debe ser REDUCE_PLAZO o REDUCE_CUOTA."),
            };

    private static MetodoAmortizacion InferirMetodoAmortizacion(IReadOnlyList<CuotaCredito> cuotas)
    {
        if (cuotas.Count < 2)
        {
            return MetodoAmortizacion.Frances;
        }

        var ordenadas = cuotas.OrderBy(static c => c.Numero).ToArray();
        var capitalBase = ordenadas[0].Capital.Centavos;
        // En el método alemán el abono a capital de las cuotas no finales es constante (tolerancia ±1 centavo por redondeo).
        var limite = ordenadas.Length > 2 ? ordenadas.Length - 1 : ordenadas.Length;
        for (var i = 1; i < limite; i++)
        {
            if (Math.Abs(ordenadas[i].Capital.Centavos - capitalBase) > 1L)
            {
                return MetodoAmortizacion.Frances;
            }
        }

        return MetodoAmortizacion.Aleman;
    }

    private static int CalcularNumeroCuotasExacto(
        Guid creditoId,
        MetodoAmortizacion metodo,
        CuotaCredito[] cuotasPendientes,
        Dinero capitalRestante,
        Tasa tasaNominalAnual,
        int baseDiasAnio,
        DateOnly fechaCorte,
        DateOnly fechaPrimerVencimiento)
    {
        var maxCuotas = cuotasPendientes.Length - 1;
        if (metodo == MetodoAmortizacion.Aleman)
        {
            var capitalBase = cuotasPendientes[0].Capital.Centavos;
            if (capitalBase > 0)
            {
                var calculadas = (int)Math.Ceiling((decimal)capitalRestante.Centavos / capitalBase);
                return Math.Clamp(calculadas, 1, maxCuotas);
            }
        }

        // Método francés (o respaldo): menor número de cuotas cuya primera cuota no supera la cuota original.
        var cuotaObjetivo = cuotasPendientes[0].TotalCuota.Centavos;
        for (var n = 1; n <= maxCuotas; n++)
        {
            var tabla = TablaAmortizacion.Generar(
                creditoId,
                metodo,
                capitalRestante,
                n,
                tasaNominalAnual,
                baseDiasAnio,
                fechaCorte,
                fechaPrimerVencimiento,
                retencionesIniciales: null);
            if (tabla.EsExito && tabla.Valor.Cuotas.Count > 0 && tabla.Valor.Cuotas[0].TotalCuota.Centavos <= cuotaObjetivo)
            {
                return n;
            }
        }

        return maxCuotas;
    }
}
