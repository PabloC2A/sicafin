using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.OriginacionDeCredito;

namespace SICAFIN.Dominio.Credito;

/// <summary>Recomendaciones permitidas por <c>cre_analisis_credito.recomendacion</c>.</summary>
public enum RecomendacionAnalisisCredito
{
    /// <summary>Capacidad de pago suficiente, sin alertas de riesgo ni vinculación.</summary>
    Aprobar,

    /// <summary>Sobreendeudamiento, capacidad insuficiente o evaluación 5C por debajo del umbral mínimo.</summary>
    Negar,

    /// <summary>Capacidad suficiente, pero requiere condiciones adicionales o nivel de aprobación de vinculados.</summary>
    AprobarConCondiciones,
}

/// <summary>
/// Resultado de consulta externa de buró ingresado manualmente por el oficial con consentimiento
/// previo del socio (<c>cre_consulta_buro</c>; <c>SCRUM-69 / CU-D5.3</c>, <c>CA-3</c>).
/// </summary>
public sealed class ConsultaBuroManual
{
    /// <summary>Longitud máxima del nombre del buró en <c>cre_consulta_buro.buro</c>.</summary>
    public const int LongitudMaximaBuro = 200;

    private const long MontoMaximoCentavos = Dinero.MaximoCentavos;

    private ConsultaBuroManual(
        Guid consultaBuroId,
        Guid analisisId,
        string buro,
        DateTimeOffset fechaUtc,
        int puntaje,
        Dinero deudaSistema,
        int maxDiasMora,
        Guid consentimientoId,
        Guid? archivoId)
    {
        ConsultaBuroId = consultaBuroId;
        AnalisisId = analisisId;
        Buro = buro;
        FechaUtc = fechaUtc;
        Puntaje = puntaje;
        DeudaSistema = deudaSistema;
        MaxDiasMora = maxDiasMora;
        ConsentimientoId = consentimientoId;
        ArchivoId = archivoId;
    }

    /// <summary>Identificador único de la consulta manual (<c>cre_consulta_buro.consulta_buro_id</c>).</summary>
    public Guid ConsultaBuroId { get; }

    /// <summary>Identificador del análisis de crédito al que respalda.</summary>
    public Guid AnalisisId { get; }

    /// <summary>Nombre del buró consultado fuera del sistema por el oficial.</summary>
    public string Buro { get; }

    /// <summary>Fecha y hora UTC del reporte ingresado manualmente.</summary>
    public DateTimeOffset FechaUtc { get; }

    /// <summary>Puntaje crediticio reportado por el buró.</summary>
    public int Puntaje { get; }

    /// <summary>Deuda vigente en el sistema financiero reportada en centavos.</summary>
    public Dinero DeudaSistema { get; }

    /// <summary>Máximo de días de mora reportados.</summary>
    public int MaxDiasMora { get; }

    /// <summary>Identificador del consentimiento otorgado por el socio (<c>per_consentimiento_datos</c>).</summary>
    public Guid ConsentimientoId { get; }

    /// <summary>Archivo digital opcional de respaldo del reporte de buró.</summary>
    public Guid? ArchivoId { get; }

    /// <summary>Crea y valida el registro manual de consulta de buró.</summary>
    public static Resultado<ConsultaBuroManual> Crear(
        Guid consultaBuroId,
        Guid analisisId,
        string buro,
        DateTimeOffset fechaUtc,
        int puntaje,
        Dinero deudaSistema,
        int maxDiasMora,
        Guid consentimientoId,
        Guid? archivoId = null)
    {
        if (consultaBuroId == Guid.Empty)
        {
            return Error.Funcional("E-CRE-BURO-ID", "El identificador de la consulta de buró es obligatorio.");
        }

        if (analisisId == Guid.Empty)
        {
            return Error.Funcional("E-CRE-ANALISIS-ID", "El identificador del análisis de crédito es obligatorio.");
        }

        var buroLimpio = buro?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(buroLimpio) || buroLimpio.Length > LongitudMaximaBuro)
        {
            return Error.Funcional(
                "E-CRE-BURO-NOMBRE",
                "El nombre del buró es obligatorio y no debe superar los 200 caracteres.");
        }

        if (fechaUtc == default)
        {
            return Error.Funcional("E-CRE-BURO-FECHA", "La fecha de consulta del buró es obligatoria.");
        }

        if (puntaje < 0)
        {
            return Error.Funcional("E-CRE-BURO-PUNTAJE", "El puntaje de buró no puede ser negativo.");
        }

        if (deudaSistema.Centavos < 0 || deudaSistema.Centavos > MontoMaximoCentavos)
        {
            return Error.Funcional("E-CRE-BURO-DEUDA", "La deuda reportada en el sistema debe ser mayor o igual a cero.");
        }

        if (maxDiasMora < 0)
        {
            return Error.Funcional("E-CRE-BURO-MORA", "Los días máximos de mora no pueden ser negativos.");
        }

        if (consentimientoId == Guid.Empty)
        {
            return Error.Funcional(
                "E-CRE-BURO-SIN-CONSENTIMIENTO",
                "El registro del resultado de buró requiere consentimiento vigente del socio.");
        }

        if (archivoId is { } idArchivo && idArchivo == Guid.Empty)
        {
            return Error.Funcional("E-CRE-BURO-ARCHIVO", "El identificador del archivo de respaldo del buró no es válido.");
        }

        return new ConsultaBuroManual(
            consultaBuroId,
            analisisId,
            buroLimpio,
            fechaUtc.ToUniversalTime(),
            puntaje,
            deudaSistema,
            maxDiasMora,
            consentimientoId,
            archivoId);
    }

    /// <summary>Reconstruye una consulta de buró desde almacenamiento confiable.</summary>
    public static ConsultaBuroManual Reconstruir(
        Guid consultaBuroId,
        Guid analisisId,
        string buro,
        DateTimeOffset fechaUtc,
        int puntaje,
        Dinero deudaSistema,
        int maxDiasMora,
        Guid consentimientoId,
        Guid? archivoId) =>
        new(
            consultaBuroId,
            analisisId,
            buro,
            fechaUtc,
            puntaje,
            deudaSistema,
            maxDiasMora,
            consentimientoId,
            archivoId);
}

/// <summary>
/// Análisis de capacidad de pago y evaluación 5C de una solicitud de crédito (<c>cre_analisis_credito</c>;
/// <c>SCRUM-69 / CU-D5.3</c>). No emplea el género como criterio de evaluación (<c>DEC-61</c>,
/// JPRFM-2026-008-F Art. 4).
/// </summary>
public sealed class AnalisisCredito
{
    /// <summary>Puntaje máximo admitido en cada dimensión de la evaluación 5C.</summary>
    public const int PuntajeMaximo5C = 100;

    /// <summary>Ratio máximo de endeudamiento por defecto (40 % = 400_000 millonésimas) cuando no existe parámetro específico.</summary>
    public static readonly Tasa RatioMaximoEndeudamientoDefecto = Tasa.DePorcentaje(40m);

    /// <summary>Base de días por año por defecto (360) cuando no existe parámetro vigente.</summary>
    public const int BaseDiasAnioDefecto = 360;

    private const long MontoMaximoCentavos = Dinero.MaximoCentavos;
    private const long RatioMaximoMillonesimas = Tasa.MaximoMillonesimas;
    private const decimal UmbralPromedio5CNegar = 50m;
    private const decimal UmbralPromedio5CAprobar = 75m;

    private AnalisisCredito(
        Guid analisisId,
        Guid solicitudId,
        Dinero ingresos,
        Dinero gastos,
        Dinero deudasMensuales,
        Dinero capacidadPago,
        Dinero cuotaPropuesta,
        Tasa ratioEndeudamiento,
        bool sobreendeudado,
        int puntajeCaracter,
        int puntajeCapacidad,
        int puntajeCapital,
        int puntajeColateral,
        int puntajeCondiciones,
        RecomendacionAnalisisCredito recomendacion,
        Guid analistaId,
        bool socioVinculado,
        ConsultaBuroManual? consultaBuro)
    {
        AnalisisId = analisisId;
        SolicitudId = solicitudId;
        Ingresos = ingresos;
        Gastos = gastos;
        DeudasMensuales = deudasMensuales;
        CapacidadPago = capacidadPago;
        CuotaPropuesta = cuotaPropuesta;
        RatioEndeudamiento = ratioEndeudamiento;
        Sobreendeudado = sobreendeudado;
        PuntajeCaracter = puntajeCaracter;
        PuntajeCapacidad = puntajeCapacidad;
        PuntajeCapital = puntajeCapital;
        PuntajeColateral = puntajeColateral;
        PuntajeCondiciones = puntajeCondiciones;
        Recomendacion = recomendacion;
        AnalistaId = analistaId;
        SocioVinculado = socioVinculado;
        ConsultaBuro = consultaBuro;
    }

    /// <summary>Identificador único del análisis (<c>cre_analisis_credito.analisis_id</c>).</summary>
    public Guid AnalisisId { get; }

    /// <summary>Identificador de la solicitud de crédito analizada.</summary>
    public Guid SolicitudId { get; }

    /// <summary>Ingresos mensuales declarados del socio en centavos.</summary>
    public Dinero Ingresos { get; }

    /// <summary>Gastos mensuales declarados del socio en centavos.</summary>
    public Dinero Gastos { get; }

    /// <summary>Cuotas mensuales de deudas vigentes declaradas en centavos.</summary>
    public Dinero DeudasMensuales { get; }

    /// <summary>Capacidad de pago mensual disponible en centavos (<c>max(0, ingresos - gastos - deudas)</c>).</summary>
    public Dinero CapacidadPago { get; }

    /// <summary>Cuota mensual estimada de la operación propuesta en centavos.</summary>
    public Dinero CuotaPropuesta { get; }

    /// <summary>Relación deuda total / ingresos expresada en millonésimas.</summary>
    public Tasa RatioEndeudamiento { get; }

    /// <summary>Indica si la operación supera la capacidad de pago o el límite máximo de endeudamiento.</summary>
    public bool Sobreendeudado { get; }

    /// <summary>Evaluación 5C: Carácter (0..100).</summary>
    public int PuntajeCaracter { get; }

    /// <summary>Evaluación 5C: Capacidad (0..100).</summary>
    public int PuntajeCapacidad { get; }

    /// <summary>Evaluación 5C: Capital (0..100).</summary>
    public int PuntajeCapital { get; }

    /// <summary>Evaluación 5C: Colateral (0..100).</summary>
    public int PuntajeColateral { get; }

    /// <summary>Evaluación 5C: Condiciones (0..100).</summary>
    public int PuntajeCondiciones { get; }

    /// <summary>Recomendación técnica derivada de capacidad de pago, endeudamiento, 5C y vinculación.</summary>
    public RecomendacionAnalisisCredito Recomendacion { get; }

    /// <summary>Identificador del usuario oficial de crédito que ejecutó el análisis.</summary>
    public Guid AnalistaId { get; }

    /// <summary>Indica si el socio está vinculado a dignatarios o empleados vigentes de la caja (<c>CA-2</c>).</summary>
    public bool SocioVinculado { get; }

    /// <summary>Indica si la resolución exige el nivel de aprobación de operaciones con vinculados (<c>CA-2</c>).</summary>
    public bool RequiereAprobacionVinculados => SocioVinculado;

    /// <summary>Resultado de buró ingresado manualmente por el oficial cuando aplica (<c>CA-3</c>).</summary>
    public ConsultaBuroManual? ConsultaBuro { get; }

    /// <summary>
    /// Crea y evalúa un análisis de capacidad de pago usando aritmética exacta (<see cref="Dinero"/>,
    /// <see cref="Tasa"/> y <see cref="MidpointRounding.AwayFromZero"/>) sin depender del género del socio.
    /// </summary>
    public static Resultado<AnalisisCredito> Crear(
        Guid analisisId,
        Guid solicitudId,
        Dinero montoSolicitado,
        int plazoMeses,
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
        int baseDiasAnio = BaseDiasAnioDefecto,
        ConsultaBuroManual? consultaBuro = null)
    {
        if (analisisId == Guid.Empty)
        {
            return Error.Funcional("E-CRE-ANALISIS-ID", "El identificador del análisis de crédito es obligatorio.");
        }

        if (solicitudId == Guid.Empty)
        {
            return Error.Funcional("E-CRE-SOLICITUD-ID", "El identificador de la solicitud de crédito es obligatorio.");
        }

        if (analistaId == Guid.Empty)
        {
            return Error.Funcional("E-CRE-ANALISTA-ID", "El identificador del oficial analista es obligatorio.");
        }

        if (montoSolicitado.Centavos <= 0 || plazoMeses <= 0)
        {
            return Error.Funcional("E-CRE-SOLICITUD-DATOS", "El monto y el plazo de la solicitud deben ser mayores que cero.");
        }

        if (tasaNominalAnual.Millonesimas < 0)
        {
            return Error.Funcional("E-CRE-TASA-INVALIDA", "La tasa nominal anual del producto no puede ser negativa.");
        }

        if (baseDiasAnio <= 0)
        {
            return Error.Funcional("E-CRE-BASE-DIAS", "La base de días del año debe ser mayor que cero.");
        }

        if (ingresos.Centavos < 0 || ingresos.Centavos > MontoMaximoCentavos)
        {
            return Error.Funcional("E-CRE-INGRESOS-INVALIDOS", "Los ingresos mensuales deben ser mayores o iguales a cero.");
        }

        if (gastos.Centavos < 0 || gastos.Centavos > MontoMaximoCentavos)
        {
            return Error.Funcional("E-CRE-GASTOS-INVALIDOS", "Los gastos mensuales deben ser mayores o iguales a cero.");
        }

        if (deudasMensuales.Centavos < 0 || deudasMensuales.Centavos > MontoMaximoCentavos)
        {
            return Error.Funcional("E-CRE-DEUDAS-INVALIDAS", "Las deudas mensuales deben ser mayores o iguales a cero.");
        }

        if (!PuntajeValido(puntajeCaracter)
            || !PuntajeValido(puntajeCapacidad)
            || !PuntajeValido(puntajeCapital)
            || !PuntajeValido(puntajeColateral)
            || !PuntajeValido(puntajeCondiciones))
        {
            return Error.Funcional(
                "E-CRE-PUNTAJE-5C",
                $"Cada puntaje de la evaluación 5C debe estar entre 0 y {PuntajeMaximo5C}.");
        }

        if (consultaBuro is not null && consultaBuro.AnalisisId != analisisId)
        {
            return Error.Funcional(
                "E-CRE-BURO-ANALISIS",
                "La consulta de buró no corresponde al análisis de crédito en curso.");
        }

        var cuotaPropuesta = CalcularCuotaPropuesta(
            montoSolicitado,
            plazoMeses,
            tasaNominalAnual,
            metodoAmortizacion,
            baseDiasAnio);

        var disponibleCentavos = ingresos.Centavos - gastos.Centavos - deudasMensuales.Centavos;
        var capacidadPago = Dinero.DeCentavos(Math.Max(0L, disponibleCentavos));

        var cargaDeudaMensualCentavos = checked(deudasMensuales.Centavos + cuotaPropuesta.Centavos);
        var ratioEndeudamiento = CalcularRatioEndeudamiento(cargaDeudaMensualCentavos, ingresos.Centavos);

        var limiteRatio = ratioMaximoEndeudamiento ?? RatioMaximoEndeudamientoDefecto;
        if (limiteRatio.Millonesimas <= 0)
        {
            return Error.Funcional(
                "E-CRE-RATIO-LIMITE",
                "El límite máximo de endeudamiento vigente debe ser mayor que cero.");
        }

        var sobreendeudado = cuotaPropuesta.Centavos > capacidadPago.Centavos
            || ratioEndeudamiento.Millonesimas > limiteRatio.Millonesimas;

        var promedio5C = (puntajeCaracter + puntajeCapacidad + puntajeCapital + puntajeColateral + puntajeCondiciones) / 5m;

        var recomendacion = DeterminarRecomendacion(
            capacidadPago,
            sobreendeudado,
            promedio5C,
            socioVinculado,
            consultaBuro);

        return new AnalisisCredito(
            analisisId,
            solicitudId,
            ingresos,
            gastos,
            deudasMensuales,
            capacidadPago,
            cuotaPropuesta,
            ratioEndeudamiento,
            sobreendeudado,
            puntajeCaracter,
            puntajeCapacidad,
            puntajeCapital,
            puntajeColateral,
            puntajeCondiciones,
            recomendacion,
            analistaId,
            socioVinculado,
            consultaBuro);
    }

    /// <summary>Reconstruye un análisis existente desde almacenamiento confiable.</summary>
    public static AnalisisCredito Reconstruir(
        Guid analisisId,
        Guid solicitudId,
        Dinero ingresos,
        Dinero gastos,
        Dinero deudasMensuales,
        Dinero capacidadPago,
        Dinero cuotaPropuesta,
        Tasa ratioEndeudamiento,
        bool sobreendeudado,
        int puntajeCaracter,
        int puntajeCapacidad,
        int puntajeCapital,
        int puntajeColateral,
        int puntajeCondiciones,
        RecomendacionAnalisisCredito recomendacion,
        Guid analistaId,
        bool socioVinculado,
        ConsultaBuroManual? consultaBuro = null) =>
        new(
            analisisId,
            solicitudId,
            ingresos,
            gastos,
            deudasMensuales,
            capacidadPago,
            cuotaPropuesta,
            ratioEndeudamiento,
            sobreendeudado,
            puntajeCaracter,
            puntajeCapacidad,
            puntajeCapital,
            puntajeColateral,
            puntajeCondiciones,
            recomendacion,
            analistaId,
            socioVinculado,
            consultaBuro);

    /// <summary>
    /// Calcula la cuota mensual estimada en centavos exactos con <see cref="MidpointRounding.AwayFromZero"/>
    /// sin usar punto flotante binario (<c>float</c>/<c>double</c>).
    /// </summary>
    public static Dinero CalcularCuotaPropuesta(
        Dinero montoSolicitado,
        int plazoMeses,
        Tasa tasaNominalAnual,
        MetodoAmortizacion metodoAmortizacion,
        int baseDiasAnio = BaseDiasAnioDefecto)
    {
        var capitalCentavos = (decimal)montoSolicitado.Centavos;
        var tasaMensual = tasaNominalAnual.AProporcion() * 30m / baseDiasAnio;

        if (tasaMensual == 0m)
        {
            return Dinero.DeCentavos(checked((long)Math.Round(
                capitalCentavos / plazoMeses,
                0,
                MidpointRounding.AwayFromZero)));
        }

        if (metodoAmortizacion == MetodoAmortizacion.Aleman)
        {
            var cuotaAleman = (capitalCentavos / plazoMeses) + (capitalCentavos * tasaMensual);
            return Dinero.DeCentavos(checked((long)Math.Round(
                cuotaAleman,
                0,
                MidpointRounding.AwayFromZero)));
        }

        // Sistema francés: cuota = P * i * (1 + i)^n / ((1 + i)^n - 1) en decimal exacto.
        var factor = 1m;
        var baseFactor = 1m + tasaMensual;
        for (var i = 0; i < plazoMeses; i++)
        {
            factor *= baseFactor;
        }

        var cuotaFrances = capitalCentavos * (tasaMensual * factor) / (factor - 1m);
        return Dinero.DeCentavos(checked((long)Math.Round(
            cuotaFrances,
            0,
            MidpointRounding.AwayFromZero)));
    }

    /// <summary>Devuelve el literal canónico persistido en <c>cre_analisis_credito.recomendacion</c>.</summary>
    public string RecomendacionComoTexto() => RecomendacionComoTexto(Recomendacion);

    /// <summary>Devuelve el literal canónico persistido en <c>cre_analisis_credito.recomendacion</c>.</summary>
    public static string RecomendacionComoTexto(RecomendacionAnalisisCredito recomendacion) => recomendacion switch
    {
        RecomendacionAnalisisCredito.Aprobar => "APROBAR",
        RecomendacionAnalisisCredito.Negar => "NEGAR",
        RecomendacionAnalisisCredito.AprobarConCondiciones => "APROBAR_CON_CONDICIONES",
        _ => throw new InvalidOperationException("Recomendación de análisis de crédito no soportada."),
    };

    /// <summary>Convierte un texto hacia <see cref="RecomendacionAnalisisCredito"/> sin lanzar excepciones.</summary>
    public static Resultado<RecomendacionAnalisisCredito> ParsearRecomendacion(string? valor) =>
        (valor?.Trim().ToUpperInvariant()) switch
        {
            "APROBAR" => RecomendacionAnalisisCredito.Aprobar,
            "NEGAR" => RecomendacionAnalisisCredito.Negar,
            "APROBAR_CON_CONDICIONES" => RecomendacionAnalisisCredito.AprobarConCondiciones,
            _ => Error.Funcional(
                "E-CRE-RECOMENDACION",
                "La recomendación de análisis de crédito indicada no es válida."),
        };

    private static bool PuntajeValido(int puntaje) => puntaje is >= 0 and <= PuntajeMaximo5C;

    private static Tasa CalcularRatioEndeudamiento(long cargaDeudaMensualCentavos, long ingresosCentavos)
    {
        if (cargaDeudaMensualCentavos <= 0)
        {
            return Tasa.Cero;
        }

        if (ingresosCentavos <= 0)
        {
            return Tasa.DeMillonesimas(RatioMaximoMillonesimas);
        }

        var proporcion = (decimal)cargaDeudaMensualCentavos / ingresosCentavos;
        var millonesimasDecimal = Math.Round(proporcion * 1_000_000m, 0, MidpointRounding.AwayFromZero);
        if (millonesimasDecimal >= RatioMaximoMillonesimas)
        {
            return Tasa.DeMillonesimas(RatioMaximoMillonesimas);
        }

        return Tasa.DeMillonesimas(checked((long)millonesimasDecimal));
    }

    private static RecomendacionAnalisisCredito DeterminarRecomendacion(
        Dinero capacidadPago,
        bool sobreendeudado,
        decimal promedio5C,
        bool socioVinculado,
        ConsultaBuroManual? consultaBuro)
    {
        if (sobreendeudado || capacidadPago.Centavos <= 0 || promedio5C < UmbralPromedio5CNegar)
        {
            return RecomendacionAnalisisCredito.Negar;
        }

        if (socioVinculado || promedio5C < UmbralPromedio5CAprobar || (consultaBuro is not null && consultaBuro.MaxDiasMora > 0))
        {
            return RecomendacionAnalisisCredito.AprobarConCondiciones;
        }

        return RecomendacionAnalisisCredito.Aprobar;
    }
}
