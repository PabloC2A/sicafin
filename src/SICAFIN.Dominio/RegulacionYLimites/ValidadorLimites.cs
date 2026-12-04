using System.Globalization;
using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.RegulacionYLimites;

/// <summary>Resultado cualitativo de la evaluación de un límite normativo o prudencial.</summary>
public enum NivelEvaluacionLimite
{
    /// <summary>La operación cumple el límite y está por debajo del umbral preventivo del 90 %.</summary>
    Permitido,

    /// <summary>La operación alcanza o supera el 90 % del límite sin sobrepasarlo; devuelve una advertencia sin bloquear. La unidad consumidora la registra y presenta (CA-2).</summary>
    AlertaNoventaPorCiento,

    /// <summary>La operación incumple el límite vigente y debe bloquearse con mensaje funcional.</summary>
    Bloqueado,
}

/// <summary>Catálogo de límites normativos y prudenciales evaluados por <see cref="ValidadorLimites"/>.</summary>
public enum TipoLimiteNormativo
{
    /// <summary>Tope máximo de activos permitido para el grupo de la caja (<c>TOPE_ACTIVOS</c>).</summary>
    TopeActivos,

    /// <summary>Participación máxima de ahorro por socio respecto a los depósitos totales (<c>PCT_AHO_SOCIO</c>).</summary>
    AhorroPorSocio,

    /// <summary>Participación máxima de crédito por socio respecto a los activos totales (<c>PCT_CRED_SOCIO</c>).</summary>
    CreditoPorSocio,

    /// <summary>Proporción máxima de activos fijos respecto al activo total (<c>PCT_ACT_FIJO</c>).</summary>
    ActivosFijos,

    /// <summary>Restricción legal de operar con una sola oficina autorizada.</summary>
    OficinaUnica,

    /// <summary>Tope de acumulación y saldo para reporte RESU (<c>UMBRAL_RESU</c>).</summary>
    TopeResu,
}

/// <summary>
/// Valores normativos vigentes leídos desde <c>reg_parametro_normativo</c> sin constantes fijas
/// en el dominio (<c>SCRUM-85</c> CA-3, CA-6).
/// </summary>
public sealed record ParametrosLimitesNormativos(
    Dinero? TopeActivos = null,
    Tasa? PctAhorroSocio = null,
    Tasa? PctCreditoSocio = null,
    Tasa? PctActivoFijo = null,
    Dinero? UmbralResu = null,
    int? DiasAcumuladoUmbral = null,
    bool? TopeResuInclusivo = null);

/// <summary>
/// Magnitudes proyectadas de una operación o estado institucional para evaluar los límites
/// prudenciales aplicables. Solo los límites con datos presentes en el contexto son evaluados.
/// </summary>
public sealed record ContextoLimitesPrudenciales(
    Dinero? ActivosProyectados = null,
    Dinero? AhorroSocioProyectado = null,
    Dinero? DepositosTotales = null,
    Dinero? CreditoSocioProyectado = null,
    Dinero? ActivosTotales = null,
    Dinero? ActivosFijosProyectados = null,
    int? CantidadOficinasProyectadas = null);

/// <summary>Evaluación individual de un límite normativo o prudencial.</summary>
public sealed record EvaluacionLimite(
    TipoLimiteNormativo Tipo,
    NivelEvaluacionLimite Nivel,
    bool AlertaRepresentanteLegal,
    bool AlertaOficialCumplimiento,
    string? CodigoError,
    string? CodigoSenalPla,
    string Mensaje);

/// <summary>Resultado agregado de la evaluación de uno o más límites prudenciales.</summary>
public sealed record ResultadoEvaluacionLimites(IReadOnlyList<EvaluacionLimite> Evaluaciones)
{
    /// <summary>Indica si ningún límite evaluado resultó bloqueado.</summary>
    public bool Permitida => Bloqueo is null;

    /// <summary>Indica si el representante legal es destinatario del aviso que registra la unidad consumidora.</summary>
    public bool AlertaRepresentanteLegal => Evaluaciones.Any(static e => e.AlertaRepresentanteLegal);

    /// <summary>Indica si el oficial de cumplimiento es destinatario del aviso que registra la unidad consumidora.</summary>
    public bool AlertaOficialCumplimiento => Evaluaciones.Any(static e => e.AlertaOficialCumplimiento);

    /// <summary>Indica si alguna evaluación generó alerta preventiva o regulatoria.</summary>
    public bool TieneAlertas => AlertaRepresentanteLegal || AlertaOficialCumplimiento;

    /// <summary>Primer límite que bloqueó la operación, o <c>null</c> si fue permitida.</summary>
    public EvaluacionLimite? Bloqueo => Evaluaciones.FirstOrDefault(static e => e.Nivel == NivelEvaluacionLimite.Bloqueado);

    /// <summary>Lista completa de límites que bloquearon la operación.</summary>
    public IReadOnlyList<EvaluacionLimite> Bloqueos =>
        Evaluaciones.Where(static e => e.Nivel == NivelEvaluacionLimite.Bloqueado).ToArray();
}

/// <summary>Estrategia de dominio para evaluar un límite normativo o prudencial individual.</summary>
public interface IReglaLimiteNormativo
{
    /// <summary>Tipo de límite evaluado por la estrategia.</summary>
    TipoLimiteNormativo Tipo { get; }

    /// <summary>Indica si el contexto contiene información para evaluar la regla.</summary>
    bool Aplica(ContextoLimitesPrudenciales contexto);

    /// <summary>Evalúa el límite contra los parámetros normativos vigentes.</summary>
    Resultado<EvaluacionLimite> Evaluar(
        ContextoLimitesPrudenciales contexto,
        ParametrosLimitesNormativos parametros);
}

/// <summary>
/// Validador de límites normativos y prudenciales del dominio (<c>SD-C3</c>, <c>SCRUM-85</c>).
/// Opera exclusivamente con aritmética entera exacta (<see cref="Dinero"/>, <see cref="Tasa"/> e
/// <see cref="Int128"/>) sobre parámetros dinámicos externos, sin constantes regulatorias fijas.
/// </summary>
public static class ValidadorLimites
{
    /// <summary>Código de error cuando falta un parámetro normativo vigente requerido.</summary>
    public const string CodigoErrorParametroNoVigente = "E-REG-PARAMETRO-NO-VIGENTE";

    /// <summary>Código de error cuando los datos del contexto de límites son inválidos o incompletos.</summary>
    public const string CodigoErrorContextoInvalido = "E-REG-CONTEXTO-LIMITES";

    /// <summary>Código de error cuando un parámetro normativo tiene un valor numérico inválido.</summary>
    public const string CodigoErrorParametroInvalido = "E-REG-PARAMETRO-INVALIDO";

    /// <summary>Código de error cuando los activos proyectados superan <c>TOPE_ACTIVOS</c>.</summary>
    public const string CodigoErrorTopeActivos = "E-REG-TOPE-ACTIVOS";

    /// <summary>Código de error cuando el ahorro del socio supera <c>PCT_AHO_SOCIO</c>.</summary>
    public const string CodigoErrorLimiteAhorroSocio = "E-REG-LIMITE-AHORRO-SOCIO";

    /// <summary>Código de error cuando el crédito del socio supera <c>PCT_CRED_SOCIO</c>.</summary>
    public const string CodigoErrorLimiteCreditoSocio = "E-REG-LIMITE-CREDITO-SOCIO";

    /// <summary>Código de error cuando los activos fijos superan <c>PCT_ACT_FIJO</c>.</summary>
    public const string CodigoErrorLimiteActivoFijo = "E-REG-LIMITE-ACTIVO-FIJO";

    /// <summary>Código de error cuando la caja supera una única oficina autorizada.</summary>
    public const string CodigoErrorOficinaUnica = "E-REG-OFICINA-UNICA";

    /// <summary>Código de error funcional al alcanzar o superar <c>UMBRAL_RESU</c>.</summary>
    public const string CodigoErrorTopeResu = "E-PLA-TOPE-RESU";

    /// <summary>Código de señal PLA registrada cuando una operación se rechaza por <c>UMBRAL_RESU</c>.</summary>
    public const string CodigoSenalRechazoTopeResu = "RECHAZO_TOPE_RESU";

    private const long MillonesimasPorUnidad = 1_000_000L;
    private const int PorcentajeAlertaNumerador = 9;
    private const int PorcentajeAlertaDenominador = 10;
    private const int MaximoOficinasPermitidas = 1;

    private static readonly IReadOnlyList<IReglaLimiteNormativo> ReglasPrudenciales =
    [
        new ReglaTopeActivos(),
        ReglaLimitePorcentual.AhorroPorSocio(),
        ReglaLimitePorcentual.CreditoPorSocio(),
        ReglaLimitePorcentual.ActivosFijos(),
        new ReglaOficinaUnica(),
    ];

    /// <summary>
    /// Verifica el tope del reporte RESU sobre el saldo proyectado de la cuenta y los créditos
    /// acumulados en la ventana vigente (<c>SCRUM-85</c> CA-2, CA-4). Solo las operaciones de crédito
    /// (<paramref name="montoCreditoOperacion"/> positivo) incrementan saldo y acumulado.
    /// </summary>
    public static EvaluacionLimite VerificarTopeResu(
        Dinero saldoActual,
        Dinero creditosVentana,
        Dinero montoCreditoOperacion,
        Dinero umbralResu,
        bool topeResuInclusivo)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(creditosVentana.Centavos);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(umbralResu.Centavos);

        if (montoCreditoOperacion.Centavos <= 0)
        {
            return CrearPermitido(
                TipoLimiteNormativo.TopeResu,
                "Las operaciones de débito o monto cero no incrementan el acumulado RESU.");
        }

        var saldoProyectado = (Int128)saldoActual.Centavos + montoCreditoOperacion.Centavos;
        var creditosProyectados = (Int128)creditosVentana.Centavos + montoCreditoOperacion.Centavos;
        var umbralCentavos = (Int128)umbralResu.Centavos;

        var excede = topeResuInclusivo
            ? saldoProyectado >= umbralCentavos || creditosProyectados >= umbralCentavos
            : saldoProyectado > umbralCentavos || creditosProyectados > umbralCentavos;

        if (excede)
        {
            return new EvaluacionLimite(
                TipoLimiteNormativo.TopeResu,
                NivelEvaluacionLimite.Bloqueado,
                AlertaRepresentanteLegal: false,
                AlertaOficialCumplimiento: true,
                CodigoErrorTopeResu,
                CodigoSenalRechazoTopeResu,
                FormattableString.Invariant(
                    $"La operación proyecta un saldo de USD {FormatearCentavos(saldoProyectado)} o créditos acumulados de USD {FormatearCentavos(creditosProyectados)} frente al umbral RESU vigente de USD {umbralResu}."));
        }

        var mayorProyectado = Int128.Max(saldoProyectado, creditosProyectados);
        if (mayorProyectado > 0 && mayorProyectado * PorcentajeAlertaDenominador >= umbralCentavos * PorcentajeAlertaNumerador)
        {
            return CrearAlertaNoventaPorCiento(
                TipoLimiteNormativo.TopeResu,
                FormattableString.Invariant(
                    $"La operación alcanza al menos el 90 % del umbral RESU vigente (USD {umbralResu}) con saldo proyectado de USD {FormatearCentavos(saldoProyectado)} y créditos en ventana de USD {FormatearCentavos(creditosProyectados)}."));
        }

        return CrearPermitido(
            TipoLimiteNormativo.TopeResu,
            "La operación se encuentra dentro del umbral RESU vigente.");
    }

    /// <summary>
    /// Evalúa todos los límites prudenciales aplicables a <paramref name="contexto"/> utilizando
    /// exclusivamente los parámetros vigentes en <paramref name="parametros"/> (<c>SCRUM-85</c> CA-2, CA-3).
    /// </summary>
    public static Resultado<ResultadoEvaluacionLimites> EvaluarLimitesPrudenciales(
        ContextoLimitesPrudenciales contexto,
        ParametrosLimitesNormativos parametros)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        ArgumentNullException.ThrowIfNull(parametros);

        var evaluaciones = new List<EvaluacionLimite>();
        foreach (var regla in ReglasPrudenciales)
        {
            if (!regla.Aplica(contexto))
            {
                continue;
            }

            var resultado = regla.Evaluar(contexto, parametros);
            if (resultado.EsFallo)
            {
                return resultado.Error;
            }

            evaluaciones.Add(resultado.Valor);
        }

        return new ResultadoEvaluacionLimites(evaluaciones);
    }

    private static EvaluacionLimite CrearPermitido(TipoLimiteNormativo tipo, string mensaje) =>
        new(tipo, NivelEvaluacionLimite.Permitido, false, false, null, null, mensaje);

    private static EvaluacionLimite CrearAlertaNoventaPorCiento(TipoLimiteNormativo tipo, string mensaje) =>
        new(tipo, NivelEvaluacionLimite.AlertaNoventaPorCiento, true, true, null, null, mensaje);

    private static EvaluacionLimite CrearBloqueoPrudencial(
        TipoLimiteNormativo tipo,
        string codigoError,
        string mensaje) =>
        new(tipo, NivelEvaluacionLimite.Bloqueado, false, false, codigoError, null, mensaje);

    private static string FormatearCentavos(Int128 centavos)
    {
        var signo = centavos < 0 ? "-" : string.Empty;
        var absoluto = Int128.Abs(centavos);
        var entero = absoluto / 100;
        var fraccion = absoluto % 100;
        return string.Create(CultureInfo.InvariantCulture, $"{signo}{entero:N0}.{fraccion:00}");
    }

    private sealed class ReglaTopeActivos : IReglaLimiteNormativo
    {
        public TipoLimiteNormativo Tipo => TipoLimiteNormativo.TopeActivos;

        public bool Aplica(ContextoLimitesPrudenciales contexto) => contexto.ActivosProyectados is not null;

        public Resultado<EvaluacionLimite> Evaluar(
            ContextoLimitesPrudenciales contexto,
            ParametrosLimitesNormativos parametros)
        {
            var activos = contexto.ActivosProyectados!.Value;
            if (activos.Centavos < 0)
            {
                return Error.Funcional(CodigoErrorContextoInvalido, "Los activos proyectados no pueden ser negativos.");
            }

            if (parametros.TopeActivos is not { } tope)
            {
                return Error.Funcional(
                    CodigoErrorParametroNoVigente,
                    "No existe un parámetro TOPE_ACTIVOS vigente para evaluar el tope de activos.");
            }

            if (tope.Centavos <= 0)
            {
                return Error.Funcional(CodigoErrorParametroInvalido, "El parámetro TOPE_ACTIVOS vigente debe ser mayor que cero.");
            }

            if (activos > tope)
            {
                return CrearBloqueoPrudencial(
                    Tipo,
                    CodigoErrorTopeActivos,
                    $"Los activos proyectados (USD {activos}) superan el tope permitido para la caja (USD {tope}).");
            }

            if ((Int128)activos.Centavos * PorcentajeAlertaDenominador >= (Int128)tope.Centavos * PorcentajeAlertaNumerador)
            {
                return CrearAlertaNoventaPorCiento(
                    Tipo,
                    $"Los activos proyectados (USD {activos}) alcanzan al menos el 90 % del tope normativo (USD {tope}).");
            }

            return CrearPermitido(Tipo, "Los activos proyectados cumplen el tope vigente.");
        }
    }

    private sealed class ReglaLimitePorcentual : IReglaLimiteNormativo
    {
        private readonly Func<ContextoLimitesPrudenciales, Dinero?> _obtenerValor;
        private readonly Func<ContextoLimitesPrudenciales, Dinero?> _obtenerBase;
        private readonly Func<ParametrosLimitesNormativos, Tasa?> _obtenerTasa;
        private readonly string _codigoParametro;
        private readonly string _codigoErrorBloqueo;
        private readonly string _etiquetaValor;
        private readonly string _etiquetaBase;

        private ReglaLimitePorcentual(
            TipoLimiteNormativo tipo,
            Func<ContextoLimitesPrudenciales, Dinero?> obtenerValor,
            Func<ContextoLimitesPrudenciales, Dinero?> obtenerBase,
            Func<ParametrosLimitesNormativos, Tasa?> obtenerTasa,
            string codigoParametro,
            string codigoErrorBloqueo,
            string etiquetaValor,
            string etiquetaBase)
        {
            Tipo = tipo;
            _obtenerValor = obtenerValor;
            _obtenerBase = obtenerBase;
            _obtenerTasa = obtenerTasa;
            _codigoParametro = codigoParametro;
            _codigoErrorBloqueo = codigoErrorBloqueo;
            _etiquetaValor = etiquetaValor;
            _etiquetaBase = etiquetaBase;
        }

        public TipoLimiteNormativo Tipo { get; }

        public static ReglaLimitePorcentual AhorroPorSocio() =>
            new(
                TipoLimiteNormativo.AhorroPorSocio,
                static c => c.AhorroSocioProyectado,
                static c => c.DepositosTotales,
                static p => p.PctAhorroSocio,
                "PCT_AHO_SOCIO",
                CodigoErrorLimiteAhorroSocio,
                "El ahorro proyectado del socio",
                "los depósitos totales");

        public static ReglaLimitePorcentual CreditoPorSocio() =>
            new(
                TipoLimiteNormativo.CreditoPorSocio,
                static c => c.CreditoSocioProyectado,
                static c => c.ActivosTotales,
                static p => p.PctCreditoSocio,
                "PCT_CRED_SOCIO",
                CodigoErrorLimiteCreditoSocio,
                "El crédito proyectado del socio",
                "los activos totales");

        public static ReglaLimitePorcentual ActivosFijos() =>
            new(
                TipoLimiteNormativo.ActivosFijos,
                static c => c.ActivosFijosProyectados,
                static c => c.ActivosTotales,
                static p => p.PctActivoFijo,
                "PCT_ACT_FIJO",
                CodigoErrorLimiteActivoFijo,
                "Los activos fijos proyectados",
                "los activos totales");

        public bool Aplica(ContextoLimitesPrudenciales contexto) => _obtenerValor(contexto) is not null;

        public Resultado<EvaluacionLimite> Evaluar(
            ContextoLimitesPrudenciales contexto,
            ParametrosLimitesNormativos parametros)
        {
            var valor = _obtenerValor(contexto)!.Value;
            if (_obtenerBase(contexto) is not { } baseTotal)
            {
                return Error.Funcional(
                    CodigoErrorContextoInvalido,
                    $"Debe proporcionar {_etiquetaBase} para evaluar el límite {_codigoParametro}.");
            }

            if (valor.Centavos < 0 || baseTotal.Centavos < 0)
            {
                return Error.Funcional(
                    CodigoErrorContextoInvalido,
                    $"Los montos para evaluar {_codigoParametro} no pueden ser negativos.");
            }

            if (_obtenerTasa(parametros) is not { } porcentaje)
            {
                return Error.Funcional(
                    CodigoErrorParametroNoVigente,
                    $"No existe un parámetro {_codigoParametro} vigente para evaluar el límite prudencial.");
            }

            if (porcentaje.Millonesimas < 0)
            {
                return Error.Funcional(
                    CodigoErrorParametroInvalido,
                    $"El parámetro {_codigoParametro} vigente no puede ser negativo.");
            }

            var proyectadoEscalado = (Int128)valor.Centavos * MillonesimasPorUnidad;
            var topeEscalado = (Int128)baseTotal.Centavos * porcentaje.Millonesimas;

            if (proyectadoEscalado > topeEscalado)
            {
                return CrearBloqueoPrudencial(
                    Tipo,
                    _codigoErrorBloqueo,
                    $"{_etiquetaValor} (USD {valor}) supera el {porcentaje} de {_etiquetaBase} (USD {baseTotal}).");
            }

            if (valor.Centavos > 0 && proyectadoEscalado * PorcentajeAlertaDenominador >= topeEscalado * PorcentajeAlertaNumerador)
            {
                return CrearAlertaNoventaPorCiento(
                    Tipo,
                    $"{_etiquetaValor} (USD {valor}) alcanza al menos el 90 % del límite permitido ({porcentaje} de USD {baseTotal}).");
            }

            return CrearPermitido(
                Tipo,
                $"{_etiquetaValor} cumple el porcentaje máximo permitido ({porcentaje}).");
        }
    }

    private sealed class ReglaOficinaUnica : IReglaLimiteNormativo
    {
        public TipoLimiteNormativo Tipo => TipoLimiteNormativo.OficinaUnica;

        public bool Aplica(ContextoLimitesPrudenciales contexto) => contexto.CantidadOficinasProyectadas is not null;

        public Resultado<EvaluacionLimite> Evaluar(
            ContextoLimitesPrudenciales contexto,
            ParametrosLimitesNormativos parametros)
        {
            var cantidad = contexto.CantidadOficinasProyectadas!.Value;
            if (cantidad < 0)
            {
                return Error.Funcional(
                    CodigoErrorContextoInvalido,
                    "La cantidad proyectada de oficinas no puede ser negativa.");
            }

            if (cantidad > MaximoOficinasPermitidas)
            {
                return CrearBloqueoPrudencial(
                    Tipo,
                    CodigoErrorOficinaUnica,
                    $"La caja solo puede operar con una oficina autorizada; la proyección contempla {cantidad}.");
            }

            return CrearPermitido(
                Tipo,
                "La caja cumple la restricción normativa de oficina única.");
        }
    }
}
