using System.Globalization;
using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.Regulacion;

/// <summary>
/// Validador de límites normativos y prudenciales del dominio.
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
    /// Verifica el tope de activos vigente contra los activos totales de la caja (JPRF Art. 316).
    /// </summary>
    public static Resultado<EvaluacionLimite> VerificarTopeActivos(Dinero activosTotales, Dinero topeActivos)
    {
        if (activosTotales.Centavos < 0)
        {
            return Error.Funcional(CodigoErrorContextoInvalido, "Los activos totales no pueden ser negativos.");
        }

        if (topeActivos.Centavos <= 0)
        {
            return Error.Funcional(CodigoErrorParametroInvalido, "El parámetro TOPE_ACTIVOS vigente debe ser mayor que cero.");
        }

        if (activosTotales > topeActivos)
        {
            return CrearBloqueoPrudencial(
                TipoLimiteNormativo.TopeActivos,
                CodigoErrorTopeActivos,
                $"Los activos totales (USD {activosTotales}) superan el tope vigente (USD {topeActivos}).");
        }

        if ((Int128)activosTotales.Centavos * PorcentajeAlertaDenominador >= (Int128)topeActivos.Centavos * PorcentajeAlertaNumerador)
        {
            return CrearAlertaNoventaPorCiento(
                TipoLimiteNormativo.TopeActivos,
                $"Los activos totales (USD {activosTotales}) alcanzan al menos el 90 % del tope normativo (USD {topeActivos}).");
        }

        return CrearPermitido(TipoLimiteNormativo.TopeActivos, "Los activos totales cumplen el tope vigente.");
    }

    /// <summary>
    /// Verifica el tope del reporte RESU sobre el saldo proyectado de la cuenta y los créditos
    /// acumulados en la ventana vigente. Solo las operaciones de crédito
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
                    $"La operación proyecta un saldo de USD {Dinero.FormatearCentavos(saldoProyectado)} o créditos acumulados de USD {Dinero.FormatearCentavos(creditosProyectados)} frente al umbral RESU vigente de USD {umbralResu}."));
        }

        var mayorProyectado = Int128.Max(saldoProyectado, creditosProyectados);
        if (mayorProyectado > 0 && mayorProyectado * PorcentajeAlertaDenominador >= umbralCentavos * PorcentajeAlertaNumerador)
        {
            return CrearAlertaNoventaPorCiento(
                TipoLimiteNormativo.TopeResu,
                FormattableString.Invariant(
                    $"La operación alcanza al menos el 90 % del umbral RESU vigente (USD {umbralResu}) con saldo proyectado de USD {Dinero.FormatearCentavos(saldoProyectado)} y créditos en ventana de USD {Dinero.FormatearCentavos(creditosProyectados)}."));
        }

        return CrearPermitido(
            TipoLimiteNormativo.TopeResu,
            "La operación se encuentra dentro del umbral RESU vigente.");
    }

    /// <summary>
    /// Evalúa el límite <c>PCT_AHO_SOCIO</c> y el régimen de arranque <c>LIM5_*</c>
    /// para un depósito de ahorro. Calcula el monto
    /// máximo admisible en caso de rechazo y el porcentaje de participación del socio para alertar al
    /// representante legal y al órgano de control cuando aplica la excepción de arranque.
    /// </summary>
    public static Resultado<EvaluacionDepositoLimite> VerificarDeposito(
        Dinero saldoSocioActual,
        Dinero montoDeposito,
        Dinero totalDepositosActuales,
        int sociosConSaldoActuales,
        ParametrosLimitesNormativos parametros)
    {
        ArgumentNullException.ThrowIfNull(parametros);

        if (montoDeposito.Centavos <= 0)
        {
            return Error.Funcional(
                CodigoErrorContextoInvalido,
                "El monto del depósito para evaluar PCT_AHO_SOCIO debe ser mayor que cero.");
        }

        if (saldoSocioActual.Centavos < 0 || totalDepositosActuales.Centavos < 0 || sociosConSaldoActuales < 0)
        {
            return Error.Funcional(
                CodigoErrorContextoInvalido,
                "Los saldos y conteos de captaciones para evaluar PCT_AHO_SOCIO no pueden ser negativos.");
        }

        long ahorroProyectadoCentavos;
        long depositosTotalesProyectadosCentavos;
        try
        {
            ahorroProyectadoCentavos = checked(saldoSocioActual.Centavos + montoDeposito.Centavos);
            depositosTotalesProyectadosCentavos = checked(totalDepositosActuales.Centavos + montoDeposito.Centavos);
        }
        catch (OverflowException)
        {
            return Error.Funcional(
                CodigoErrorContextoInvalido,
                "Los montos proyectados de depósitos superan el rango admitido.");
        }

        var contexto = new ContextoLimitesPrudenciales(
            AhorroSocioProyectado: Dinero.DeCentavos(ahorroProyectadoCentavos),
            DepositosTotales: Dinero.DeCentavos(depositosTotalesProyectadosCentavos),
            SociosConSaldoActuales: sociosConSaldoActuales,
            TotalDepositosActuales: totalDepositosActuales);

        var resultado = EvaluarLimitesPrudenciales(contexto, parametros);
        if (resultado.EsFallo)
        {
            return resultado.Error;
        }

        var evaluacion = resultado.Valor.Evaluaciones[0];
        var porcentajeTexto = FormatearPorcentajeParticipacion(ahorroProyectadoCentavos, depositosTotalesProyectadosCentavos);
        var montoMaximoAdmisible = CalcularMontoMaximoAdmisible(
            saldoSocioActual.Centavos,
            totalDepositosActuales.Centavos,
            parametros.PctAhorroSocio!.Value);

        if (evaluacion.Nivel == NivelEvaluacionLimite.Bloqueado)
        {
            var textoMaximo = montoMaximoAdmisible is { } maximo
                ? $" Monto máximo admisible para este depósito: USD {maximo}."
                : string.Empty;
            var evaluacionEnriquecida = evaluacion with
            {
                Mensaje = $"{evaluacion.Mensaje} Participación proyectada del socio: {porcentajeTexto}.{textoMaximo}",
            };

            return new EvaluacionDepositoLimite(
                evaluacionEnriquecida,
                AlertaOrganoControl: false,
                montoMaximoAdmisible,
                porcentajeTexto);
        }

        if (evaluacion.ExcepcionArranqueAplicada)
        {
            var evaluacionEnriquecida = evaluacion with
            {
                Mensaje = $"{evaluacion.Mensaje} Participación proyectada del socio: {porcentajeTexto}. Se alerta al representante legal y al órgano de control.",
            };

            return new EvaluacionDepositoLimite(
                evaluacionEnriquecida,
                AlertaOrganoControl: true,
                montoMaximoAdmisible,
                porcentajeTexto);
        }

        return new EvaluacionDepositoLimite(
            evaluacion,
            AlertaOrganoControl: evaluacion.Nivel == NivelEvaluacionLimite.AlertaNoventaPorCiento,
            montoMaximoAdmisible,
            porcentajeTexto);
    }

    /// <summary>
    /// Evalúa todos los límites prudenciales aplicables a <paramref name="contexto"/> utilizando
    /// exclusivamente los parámetros vigentes en <paramref name="parametros"/>.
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

    private static string FormatearPorcentajeParticipacion(long ahorroProyectadoCentavos, long totalDepositosProyectadosCentavos)
    {
        if (totalDepositosProyectadosCentavos <= 0)
        {
            return "0.00 %";
        }

        var numerador = (Int128)ahorroProyectadoCentavos * 10_000;
        var denominador = (Int128)totalDepositosProyectadosCentavos;
        var centesimas = (numerador + (denominador / 2)) / denominador;
        var entero = centesimas / 100;
        var fraccion = centesimas % 100;
        return string.Create(CultureInfo.InvariantCulture, $"{entero}.{fraccion:00} %");
    }

    private static Dinero? CalcularMontoMaximoAdmisible(long saldoSocioActualCentavos, long totalDepositosActualesCentavos, Tasa pctMax)
    {
        if (pctMax.Millonesimas >= MillonesimasPorUnidad)
        {
            return null;
        }

        var numerador = ((Int128)totalDepositosActualesCentavos * pctMax.Millonesimas) -
            ((Int128)saldoSocioActualCentavos * MillonesimasPorUnidad);
        if (numerador <= 0)
        {
            return Dinero.Cero;
        }

        var denominador = (Int128)(MillonesimasPorUnidad - pctMax.Millonesimas);
        var maximoCentavos = numerador / denominador;
        return maximoCentavos > Dinero.MaximoCentavos
            ? null
            : Dinero.DeCentavos((long)maximoCentavos);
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
        private readonly Func<ContextoLimitesPrudenciales, Dinero, ParametrosLimitesNormativos, Tasa, Dinero, Resultado<EvaluacionLimite?>>? _evaluarExcepcionSuperacion;

        private ReglaLimitePorcentual(
            TipoLimiteNormativo tipo,
            Func<ContextoLimitesPrudenciales, Dinero?> obtenerValor,
            Func<ContextoLimitesPrudenciales, Dinero?> obtenerBase,
            Func<ParametrosLimitesNormativos, Tasa?> obtenerTasa,
            string codigoParametro,
            string codigoErrorBloqueo,
            string etiquetaValor,
            string etiquetaBase,
            Func<ContextoLimitesPrudenciales, Dinero, ParametrosLimitesNormativos, Tasa, Dinero, Resultado<EvaluacionLimite?>>? evaluarExcepcionSuperacion = null)
        {
            Tipo = tipo;
            _obtenerValor = obtenerValor;
            _obtenerBase = obtenerBase;
            _obtenerTasa = obtenerTasa;
            _codigoParametro = codigoParametro;
            _codigoErrorBloqueo = codigoErrorBloqueo;
            _etiquetaValor = etiquetaValor;
            _etiquetaBase = etiquetaBase;
            _evaluarExcepcionSuperacion = evaluarExcepcionSuperacion;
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
                "los depósitos totales",
                EvaluarExcepcionArranqueAhorro);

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
                if (_evaluarExcepcionSuperacion is not null)
                {
                    var excepcion = _evaluarExcepcionSuperacion(contexto, valor, parametros, porcentaje, baseTotal);
                    if (excepcion.EsFallo)
                    {
                        return excepcion.Error;
                    }

                    if (excepcion.Valor is { } evaluacionPermitida)
                    {
                        return evaluacionPermitida;
                    }
                }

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

        private static Resultado<EvaluacionLimite?> EvaluarExcepcionArranqueAhorro(
            ContextoLimitesPrudenciales contexto,
            Dinero valor,
            ParametrosLimitesNormativos parametros,
            Tasa porcentaje,
            Dinero baseTotal)
        {
            if (contexto.SociosConSaldoActuales < 0)
            {
                return Error.Funcional(
                    CodigoErrorContextoInvalido,
                    "La cantidad de socios con saldo actuales no puede ser negativa.");
            }

            if (contexto.TotalDepositosActuales is { Centavos: < 0 })
            {
                return Error.Funcional(
                    CodigoErrorContextoInvalido,
                    "El total de depósitos actuales no puede ser negativo.");
            }

            if (parametros.Lim5MinSociosConSaldo < 0)
            {
                return Error.Funcional(
                    CodigoErrorParametroInvalido,
                    "El parámetro LIM5_MIN_SOCIOS_CON_SALDO vigente no puede ser negativo.");
            }

            if (parametros.Lim5MinTotalDepositos is { Centavos: < 0 })
            {
                return Error.Funcional(
                    CodigoErrorParametroInvalido,
                    "El parámetro LIM5_MIN_TOTAL_DEPOSITOS vigente no puede ser negativo.");
            }

            if (parametros.Lim5RegimenArranque != true)
            {
                return Resultado<EvaluacionLimite?>.Exito(null);
            }

            if (parametros.Lim5MinSociosConSaldo is not { } minimoSocios
                || parametros.Lim5MinTotalDepositos is not { } minimoDepositos)
            {
                return Error.Funcional(CodigoErrorParametroInvalido, "Faltan los mínimos de socios o depósitos del régimen de arranque.");
            }

            var depositos = contexto.TotalDepositosActuales ?? baseTotal;
            if (contexto.SociosConSaldoActuales is not { } socios)
            {
                return Error.Funcional(CodigoErrorContextoInvalido, "Indique los socios con saldo y depósitos actuales para evaluar el arranque.");
            }

            // DEC-72: con mínimo monetario cero sigue vigente la excepción hasta que se fije ese mínimo.
            if (socios >= minimoSocios && minimoDepositos.Centavos > 0 && depositos >= minimoDepositos)
            {
                return Resultado<EvaluacionLimite?>.Exito(null);
            }

            return new EvaluacionLimite(
                TipoLimiteNormativo.AhorroPorSocio,
                NivelEvaluacionLimite.Permitido,
                AlertaRepresentanteLegal: true,
                AlertaOficialCumplimiento: false,
                CodigoError: null,
                CodigoSenalPla: null,
                Mensaje: $"El ahorro proyectado del socio (USD {valor}) supera el {porcentaje} de los depósitos totales (USD {baseTotal}), pero se permite por excepción del régimen de arranque vigente.",
                ExcepcionArranqueAplicada: true);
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
