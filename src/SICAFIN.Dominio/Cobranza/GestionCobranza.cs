using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.Cobranza;

/// <summary>Etapas permitidas por <c>cre_gestion_cobranza.etapa</c>.</summary>
public enum EtapaCobranza
{
    Preventiva,
    Extrajudicial,
    Judicial,
}

/// <summary>Medios permitidos por <c>cre_gestion_cobranza.medio</c>.</summary>
public enum MedioCobranza
{
    RecordatorioPrevio,
    Llamada,
    Visita,
    NotificacionGarante,
    Demanda,
}

/// <summary>Resultados permitidos por <c>cre_gestion_cobranza.resultado</c>.</summary>
public enum ResultadoCobranza
{
    Contactado,
    CompromisoPago,
    Pago,
    SinContacto,
    Negativa,
}

/// <summary>
/// Gestión de cobranza registrada en el historial de un crédito (<c>cre_gestion_cobranza</c>;
/// ). Nunca cobra cargos por notificación al socio.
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
    /// requisitos de etapa judicial y respaldo en prórrogas/justificaciones.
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
        Guid gestorId,
        string? abogadoPatrocinador = null,
        Guid? archivoRespaldoId = null) =>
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
            abogadoPatrocinador,
            archivoRespaldoId);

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
