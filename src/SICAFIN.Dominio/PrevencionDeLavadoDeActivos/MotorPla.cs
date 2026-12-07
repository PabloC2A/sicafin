using System.Globalization;
using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.PrevencionDeLavadoDeActivos;

/// <summary>
/// Parámetros normativos vigentes leídos desde <c>reg_parametro_normativo</c> sin valores fijos en código
/// (<c>EFECTIVO_MAXIMO</c>, <c>UMBRAL_LICITUD</c>, <c>DIAS_ACUMULADO_UMBRAL</c>; <c>SCRUM-84</c> CA-1, CA-6).
/// </summary>
public sealed record ParametrosControlEfectivo(
    Dinero EfectivoMaximo,
    Dinero UmbralLicitud,
    int DiasAcumuladoUmbral);

/// <summary>
/// Contexto acumulado de operaciones en efectivo de una persona/socio para evaluar <c>SD-C2</c>.
/// Incluye tanto ingresos como egresos que afectan efectivo (<c>afecta_efectivo = 1</c>).
/// </summary>
public sealed record ContextoControlEfectivo(
    Dinero MontoOperacion,
    bool AfectaEfectivo,
    Dinero AcumuladoVentanaEfectivo,
    Dinero AcumuladoMesEfectivo,
    DateOnly FechaOperativa);

/// <summary>Resultado determinista de la evaluación de control de lavado en efectivo (<c>SD-C2</c>).</summary>
public sealed record EvaluacionControlEfectivo(
    bool Permitida,
    bool RequiereFormularioLicitud,
    string? CodigoError,
    string? CodigoSenalPla,
    Dinero EfectivoAcumuladoMesProyectado,
    Dinero EfectivoAcumuladoVentanaProyectado,
    string Mensaje);

/// <summary>
/// Evaluador de dominio para <c>SD-C2 Control de lavado en efectivo</c> (<c>SCRUM-84</c>):
/// controla <c>EFECTIVO_MAXIMO</c> individual y acumulado en <c>DIAS_ACUMULADO_UMBRAL</c>
/// (<c>SEPS-2025-0174</c> Art. 58) y la exigencia mensual de <c>UMBRAL_LICITUD</c> (Art. 42.2).
/// El tope <c>UMBRAL_RESU</c> permanece delimitado en <c>ValidadorLimites</c> (<c>SCRUM-85</c>).
/// </summary>
public static class MotorPla
{
    public const string CodigoSenalRechazoEfectivoMaximo = "RECHAZO_EFECTIVO_MAXIMO";
    public const string CodigoSenalFraccionamiento = "FRACCIONAMIENTO";

    public const string CodigoErrorEfectivoMaximo = "E-PLA-EFECTIVO-MAXIMO";
    public const string CodigoErrorFraccionamiento = "E-PLA-FRACCIONAMIENTO";
    public const string CodigoErrorLicitudRequerida = "E-PLA-LICITUD-REQUERIDA";
    public const string CodigoErrorParametroNoVigente = "E-REG-PARAMETRO-NO-VIGENTE";
    public const string CodigoErrorParametroInvalido = "E-REG-PARAMETRO-INVALIDO";
    public const string CodigoErrorContextoInvalido = "E-PLA-CONTROL-DATOS";

    /// <summary>
    /// Evalúa una operación frente a los parámetros normativos vigentes de efectivo máximo y licitud de fondos.
    /// </summary>
    public static Resultado<EvaluacionControlEfectivo> EvaluarOperacion(
        ContextoControlEfectivo contexto,
        ParametrosControlEfectivo parametros)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        ArgumentNullException.ThrowIfNull(parametros);

        if (parametros.EfectivoMaximo.Centavos <= 0)
        {
            return Error.Funcional(
                CodigoErrorParametroInvalido,
                "El parámetro EFECTIVO_MAXIMO vigente debe ser mayor que cero.");
        }

        if (parametros.UmbralLicitud.Centavos <= 0)
        {
            return Error.Funcional(
                CodigoErrorParametroInvalido,
                "El parámetro UMBRAL_LICITUD vigente debe ser mayor que cero.");
        }

        if (parametros.DiasAcumuladoUmbral <= 0)
        {
            return Error.Funcional(
                CodigoErrorParametroInvalido,
                "El parámetro DIAS_ACUMULADO_UMBRAL vigente debe ser mayor que cero.");
        }

        if (contexto.MontoOperacion.Centavos <= 0)
        {
            return Error.Funcional(
                CodigoErrorContextoInvalido,
                "El monto de la operación a evaluar debe ser mayor que cero.");
        }

        if (contexto.AcumuladoVentanaEfectivo.Centavos < 0 || contexto.AcumuladoMesEfectivo.Centavos < 0)
        {
            return Error.Funcional(
                CodigoErrorContextoInvalido,
                "Los montos acumulados en efectivo no pueden ser negativos.");
        }

        if (contexto.FechaOperativa == default)
        {
            return Error.Funcional(
                CodigoErrorContextoInvalido,
                "La fecha operativa es obligatoria para evaluar el control de efectivo.");
        }

        if (!contexto.AfectaEfectivo)
        {
            return new EvaluacionControlEfectivo(
                Permitida: true,
                RequiereFormularioLicitud: false,
                CodigoError: null,
                CodigoSenalPla: null,
                EfectivoAcumuladoMesProyectado: contexto.AcumuladoMesEfectivo,
                EfectivoAcumuladoVentanaProyectado: contexto.AcumuladoVentanaEfectivo,
                Mensaje: "La operación no afecta efectivo y no computa para el control de efectivo máximo ni licitud de fondos.");
        }

        var proyectadoVentana = (Int128)contexto.AcumuladoVentanaEfectivo.Centavos + contexto.MontoOperacion.Centavos;
        var proyectadoMes = (Int128)contexto.AcumuladoMesEfectivo.Centavos + contexto.MontoOperacion.Centavos;
        var efectivoMaximoCentavos = (Int128)parametros.EfectivoMaximo.Centavos;

        if (contexto.MontoOperacion.Centavos >= efectivoMaximoCentavos)
        {
            return new EvaluacionControlEfectivo(
                Permitida: false,
                RequiereFormularioLicitud: false,
                CodigoError: CodigoErrorEfectivoMaximo,
                CodigoSenalPla: CodigoSenalRechazoEfectivoMaximo,
                EfectivoAcumuladoMesProyectado: contexto.AcumuladoMesEfectivo,
                EfectivoAcumuladoVentanaProyectado: Dinero.DeCentavos(SaturarALong(proyectadoVentana)),
                Mensaje: FormattableString.Invariant(
                    $"La operación en efectivo de USD {contexto.MontoOperacion} alcanza el efectivo máximo vigente de USD {parametros.EfectivoMaximo} y se rechaza."));
        }

        if (proyectadoVentana >= efectivoMaximoCentavos)
        {
            return new EvaluacionControlEfectivo(
                Permitida: false,
                RequiereFormularioLicitud: false,
                CodigoError: CodigoErrorFraccionamiento,
                CodigoSenalPla: CodigoSenalFraccionamiento,
                EfectivoAcumuladoMesProyectado: contexto.AcumuladoMesEfectivo,
                EfectivoAcumuladoVentanaProyectado: Dinero.DeCentavos(SaturarALong(proyectadoVentana)),
                Mensaje: FormattableString.Invariant(
                    $"Las operaciones en efectivo acumuladas en {parametros.DiasAcumuladoUmbral} días alcanzan USD {FormatearCentavos(proyectadoVentana)}, igual o superior al efectivo máximo vigente de USD {parametros.EfectivoMaximo}, por posible fraccionamiento."));
        }

        var requiereLicitud = proyectadoMes >= parametros.UmbralLicitud.Centavos;
        var mensaje = requiereLicitud
            ? FormattableString.Invariant(
                $"El efectivo acumulado del mes alcanza USD {FormatearCentavos(proyectadoMes)} frente al umbral de licitud vigente de USD {parametros.UmbralLicitud}; se exige formulario de licitud de fondos.")
            : "La operación cumple los límites vigentes de efectivo máximo y umbral de licitud.";

        return new EvaluacionControlEfectivo(
            Permitida: true,
            RequiereFormularioLicitud: requiereLicitud,
            CodigoError: null,
            CodigoSenalPla: null,
            EfectivoAcumuladoMesProyectado: Dinero.DeCentavos(SaturarALong(proyectadoMes)),
            EfectivoAcumuladoVentanaProyectado: Dinero.DeCentavos(SaturarALong(proyectadoVentana)),
            Mensaje: mensaje);
    }

    /// <summary>
    /// Acumula operaciones individuales o múltiples de cada socio (en efectivo o transferencia electrónica)
    /// en la ventana vigente <c>DIAS_ACUMULADO_UMBRAL</c> y selecciona las que alcanzan o superan
    /// <c>UMBRAL_RESU</c> (<c>CU-D11.4</c>, <c>SCRUM-79</c>, <c>CA-2</c>, <c>CA-3</c>).
    /// </summary>
    public static Resultado<ResultadoAcumulacionResu> AcumularResu(
        IReadOnlyList<OperacionResuCandidata> operaciones,
        Dinero umbralResu,
        bool topeInclusivo = true)
    {
        ArgumentNullException.ThrowIfNull(operaciones);

        if (umbralResu.Centavos <= 0)
        {
            return Error.Funcional(
                CodigoErrorParametroInvalido,
                "El parámetro UMBRAL_RESU vigente debe ser mayor que cero.");
        }

        foreach (var op in operaciones)
        {
            if (op.TransaccionId == Guid.Empty || op.SocioId == Guid.Empty || op.Valor.Centavos <= 0)
            {
                return Error.Funcional(
                    CodigoErrorContextoInvalido,
                    "Cada operación candidata a RESU debe tener transacción, socio y monto positivo.");
            }
        }

        var sociosReportables = new List<ResumenSocioResu>();
        var operacionesReportables = new List<OperacionResuCandidata>();

        foreach (var grupo in operaciones.GroupBy(static o => o.SocioId).OrderBy(static g => g.Key))
        {
            Int128 acumulado = 0;
            var cantidad = 0;
            foreach (var op in grupo)
            {
                acumulado += op.Valor.Centavos;
                cantidad++;
            }

            var cumpleUmbral = topeInclusivo
                ? acumulado >= umbralResu.Centavos
                : acumulado > umbralResu.Centavos;
            if (!cumpleUmbral)
            {
                continue;
            }

            sociosReportables.Add(new ResumenSocioResu(
                grupo.Key,
                Dinero.DeCentavos(SaturarALong(acumulado)),
                cantidad));
            operacionesReportables.AddRange(grupo);
        }

        var lineas = operacionesReportables
            .OrderBy(static o => o.FechaContable)
            .ThenBy(static o => o.TransaccionId)
            .Select((op, indice) => new LineaOperacionResu(
                indice + 1,
                op.TransaccionId,
                op.SocioId,
                op.Valor,
                umbralResu))
            .ToArray();

        Int128 totalReportado = 0;
        foreach (var linea in lineas)
        {
            totalReportado += linea.Valor.Centavos;
        }

        return new ResultadoAcumulacionResu(
            lineas,
            sociosReportables,
            Dinero.DeCentavos(SaturarALong(totalReportado)),
            EsNoResu: lineas.Length == 0);
    }

    private static long SaturarALong(Int128 valor) =>
        valor >= long.MaxValue ? long.MaxValue : (long)valor;

    private static string FormatearCentavos(Int128 centavos)
    {
        var signo = centavos < 0 ? "-" : string.Empty;
        var absoluto = Int128.Abs(centavos);
        var entero = absoluto / 100;
        var fraccion = absoluto % 100;
        return string.Create(CultureInfo.InvariantCulture, $"{signo}{entero:N0}.{fraccion:00}");
    }
}
