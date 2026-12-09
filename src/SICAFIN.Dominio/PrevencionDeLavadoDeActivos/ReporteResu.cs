using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.PrevencionDeLavadoDeActivos;

/// <summary>
/// Operación vigente de un socio dentro de la ventana <c>DIAS_ACUMULADO_UMBRAL</c> candidata a RESU
/// (efectivo o transferencia electrónica; <c>CU-D11.4</c>, <c>SCRUM-79</c>, <c>CA-2</c>).
/// </summary>
public sealed record OperacionResuCandidata(
    Guid TransaccionId,
    Guid SocioId,
    DateOnly FechaContable,
    Dinero Valor,
    bool AfectaEfectivo);

/// <summary>Renglón de operación persistido en <c>rep_reporte_emitido_linea</c> (<c>tipo = 'OPERACION'</c>).</summary>
public sealed record LineaOperacionResu(
    int Linea,
    Guid TransaccionId,
    Guid SocioId,
    Dinero Valor,
    Dinero UmbralAplicado);

/// <summary>Total acumulado por socio que alcanzó o superó <c>UMBRAL_RESU</c> en la ventana vigente.</summary>
public sealed record ResumenSocioResu(
    Guid SocioId,
    Dinero TotalAcumulado,
    int CantidadOperaciones);

/// <summary>Resultado determinista de acumular operaciones para el reporte RESU (<c>MotorPla.AcumularResu</c>).</summary>
public sealed record ResultadoAcumulacionResu(
    IReadOnlyList<LineaOperacionResu> Lineas,
    IReadOnlyList<ResumenSocioResu> SociosReportables,
    Dinero TotalReportado,
    bool EsNoResu);

/// <summary>
/// Emisión mensual del Reporte de Operaciones y Transacciones que Igualan o Superan el Umbral (RESU)
/// o constancia <c>NO RESU</c>, persistida en <c>rep_reporte_emitido</c> y <c>rep_reporte_emitido_linea</c>
/// (<c>CU-D11.4</c>, <c>SCRUM-79</c>, <c>DEC-43</c>, <c>ES-09</c>).
/// SICAFIN nunca se conecta a la UAFE: genera el archivo local y el oficial registra la constancia manual
/// (<c>ENVIO_MANUAL</c>).
/// </summary>
public sealed class ReporteResu
{
    public const int LongitudMaximaAcuse = 200;
    public const string ModoEnvioManual = "ENVIO_MANUAL";
    public const string ClaseNormativo = "NORMATIVO";
    public const string TipoEstructura = "ESTRUCTURA";
    public const string TipoLineaOperacion = "OPERACION";

    public const string EstadoGenerado = "GENERADO";
    public const string EstadoValidado = "VALIDADO";
    public const string EstadoFirmado = "FIRMADO";
    public const string EstadoEnviado = "ENVIADO";
    public const string EstadoAceptado = "ACEPTADO";
    public const string EstadoRechazado = "RECHAZADO";
    public const string EstadoReemplazado = "REEMPLAZADO";

    public const string CodigoEstructuraResu = "RESU";
    public const string CodigoObligacionResu = "RESU";
    public const string CodigoObligacionNoResu = "NO_RESU";

    public const string CodigoParametroUmbralResu = "UMBRAL_RESU";
    public const string CodigoParametroDiasAcumuladoUmbral = "DIAS_ACUMULADO_UMBRAL";
    public const string CodigoParametroDiaLimiteResu = "DIA_LIMITE_RESU";
    public const string CodigoParametroDiaLimiteNoReporte = "DIA_LIMITE_NO_REPORTE";
    public const string CodigoParametroPlazoCorreccion = "PLAZO_CORRECCION_VALIDACION_UAFE";
    public const int PlazoReemplazoDiasTermino = 2;

    public const string CodigoErrorDatos = "E-PLA-RESU-DATOS";
    public const string CodigoErrorPrecondicion = "E-PLA-RESU-PRECONDICION";
    public const string CodigoErrorParametro = "E-PLA-RESU-PARAMETRO";
    public const string CodigoErrorEstado = "E-PLA-RESU-ESTADO";
    public const string CodigoErrorEnvio = "E-PLA-RESU-ENVIO";
    public const string CodigoErrorAcuse = "E-PLA-RESU-ACUSE";
    public const string CodigoErrorReemplazo = "E-PLA-RESU-REEMPLAZO";

    private ReporteResu(
        Guid reporteEmitidoId,
        Guid estructuraId,
        Guid obligacionId,
        bool esNoResu,
        Guid periodoContableId,
        DateOnly fechaCorte,
        int version,
        Guid? reemplazaEmisionId,
        DateTimeOffset generadoUtc,
        Guid elaboradoPor,
        int registros,
        string estado,
        DateTimeOffset? enviadoUtc,
        string? acuseRecibo,
        Guid? acuseArchivoId,
        IReadOnlyList<LineaOperacionResu> lineas)
    {
        ReporteEmitidoId = reporteEmitidoId;
        EstructuraId = estructuraId;
        ObligacionId = obligacionId;
        EsNoResu = esNoResu;
        PeriodoContableId = periodoContableId;
        FechaCorte = fechaCorte;
        Version = version;
        ReemplazaEmisionId = reemplazaEmisionId;
        GeneradoUtc = generadoUtc;
        ElaboradoPor = elaboradoPor;
        Registros = registros;
        Estado = estado;
        EnviadoUtc = enviadoUtc;
        AcuseRecibo = acuseRecibo;
        AcuseArchivoId = acuseArchivoId;
        Lineas = lineas;
    }

    public Guid ReporteEmitidoId { get; }

    public Guid EstructuraId { get; }

    public Guid ObligacionId { get; }

    public bool EsNoResu { get; }

    public Guid PeriodoContableId { get; }

    public DateOnly FechaCorte { get; }

    public int Version { get; }

    public Guid? ReemplazaEmisionId { get; }

    public DateTimeOffset GeneradoUtc { get; }

    public Guid ElaboradoPor { get; }

    public int Registros { get; }

    public string Estado { get; }

    public DateTimeOffset? EnviadoUtc { get; }

    public string? AcuseRecibo { get; }

    public Guid? AcuseArchivoId { get; }

    public IReadOnlyList<LineaOperacionResu> Lineas { get; }

    /// <summary>Si <paramref name="fecha"/> cae en sábado, domingo o feriado vigente, avanza al siguiente día hábil.</summary>
    public static DateOnly AjustarSiguienteDiaHabil(DateOnly fecha, IReadOnlySet<DateOnly>? feriados = null)
    {
        var ajuste = CalendarioHabil.AjustarSiguienteDiaHabil(fecha, feriados, CodigoErrorDatos);
        return ajuste.EsExito ? ajuste.Valor : fecha;
    }

    /// <summary>Suma <paramref name="diasTermino"/> días hábiles (lunes a viernes excluyendo feriados) desde <paramref name="fechaBase"/>.</summary>
    public static Resultado<DateOnly> SumarDiasTermino(
        DateOnly fechaBase,
        int diasTermino,
        IReadOnlySet<DateOnly>? feriados = null)
    {
        if (diasTermino <= 0)
        {
            return Error.Funcional(CodigoErrorParametro, "El término en días hábiles debe ser mayor que cero.");
        }

        return CalendarioHabil.SumarDiasTermino(
            fechaBase,
            diasTermino,
            feriados,
            codigoErrorFecha: CodigoErrorDatos,
            codigoErrorPlazo: CodigoErrorParametro);
    }

    /// <summary>
    /// Calcula la fecha límite de presentación del RESU: día <paramref name="diaLimiteResu"/> del mes siguiente
    /// al cierre (<c>DIA_LIMITE_RESU</c>, unidad <c>DIA_DEL_MES</c>), corrido al siguiente día hábil si cae en
    /// fin de semana o feriado (<c>CA-1</c>, <c>CA-5</c>, Ley de Lavado Art. 58).
    /// </summary>
    public static Resultado<DateOnly> CalcularFechaLimiteResu(
        DateOnly fechaCorte,
        int diaLimiteResu,
        IReadOnlySet<DateOnly>? feriados = null)
    {
        if (fechaCorte == default)
        {
            return Error.Funcional(CodigoErrorDatos, "La fecha de corte del mes cerrado es obligatoria.");
        }

        if (diaLimiteResu is < 1 or > 31)
        {
            return Error.Funcional(
                CodigoErrorParametro,
                "El parámetro DIA_LIMITE_RESU debe estar entre 1 y 31.");
        }

        var mesSiguiente = fechaCorte.AddMonths(1);
        var diaEfectivo = Math.Min(diaLimiteResu, DateTime.DaysInMonth(mesSiguiente.Year, mesSiguiente.Month));
        var candidata = new DateOnly(mesSiguiente.Year, mesSiguiente.Month, diaEfectivo);
        return AjustarSiguienteDiaHabil(candidata, feriados);
    }

    /// <summary>
    /// Calcula la fecha límite de la constancia <c>NO RESU</c>: <paramref name="diasTerminoNoReporte"/> días término
    /// desde el cierre del mes (<c>DIA_LIMITE_NO_REPORTE</c>, unidad <c>DIAS_TERMINO</c>; <c>CA-1</c>, <c>CA-3</c>, <c>CA-5</c>).
    /// </summary>
    public static Resultado<DateOnly> CalcularFechaLimiteNoResu(
        DateOnly fechaCorte,
        int diasTerminoNoReporte,
        IReadOnlySet<DateOnly>? feriados = null) =>
        SumarDiasTermino(fechaCorte, diasTerminoNoReporte, feriados);

    /// <summary>
    /// Calcula el vencimiento para corregir un RESU rechazado por validación del portal UAFE
    /// (<c>PLAZO_CORRECCION_VALIDACION_UAFE</c>, 3 días término; <c>CA-4</c>, Ley de Lavado Art. 81 n) y o)).
    /// </summary>
    public static Resultado<DateOnly> CalcularFechaLimiteCorreccion(
        DateOnly fechaRechazo,
        int plazoCorreccionDiasTermino,
        IReadOnlySet<DateOnly>? feriados = null) =>
        SumarDiasTermino(fechaRechazo, plazoCorreccionDiasTermino, feriados);

    /// <summary>
    /// Calcula el vencimiento para reemplazar información ya reportada (2 días término; <c>CA-4</c>,
    /// <c>RGLOPDCLA</c> Arts. 63–65, <c>DE 298</c>).
    /// </summary>
    public static Resultado<DateOnly> CalcularFechaLimiteReemplazo(
        DateOnly fechaBase,
        IReadOnlySet<DateOnly>? feriados = null) =>
        SumarDiasTermino(fechaBase, PlazoReemplazoDiasTermino, feriados);

    /// <summary>Genera una nueva emisión RESU o constancia NO RESU en estado <c>GENERADO</c> (<c>ES-09</c>).</summary>
    public static Resultado<ReporteResu> Generar(
        Guid reporteEmitidoId,
        Guid estructuraId,
        Guid obligacionId,
        Guid periodoContableId,
        DateOnly fechaCorte,
        DateTimeOffset generadoUtc,
        Guid elaboradoPor,
        IReadOnlyList<LineaOperacionResu> lineas,
        bool esNoResu)
    {
        ArgumentNullException.ThrowIfNull(lineas);

        if (reporteEmitidoId == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "El identificador del reporte emitido es obligatorio.");
        }

        if (estructuraId == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "La estructura normativa RESU es obligatoria.");
        }

        if (obligacionId == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "La obligación normativa RESU o NO_RESU es obligatoria.");
        }

        if (periodoContableId == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "El período contable cerrado es obligatorio.");
        }

        if (fechaCorte == default)
        {
            return Error.Funcional(CodigoErrorDatos, "La fecha de corte del período cerrado es obligatoria.");
        }

        if (elaboradoPor == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "El usuario elaborador del reporte es obligatorio.");
        }

        var validacionLineas = ValidarLineas(lineas, esNoResu);
        if (validacionLineas.EsFallo)
        {
            return validacionLineas.Error;
        }

        return new ReporteResu(
            reporteEmitidoId,
            estructuraId,
            obligacionId,
            esNoResu,
            periodoContableId,
            fechaCorte,
            version: 1,
            reemplazaEmisionId: null,
            generadoUtc.ToUniversalTime(),
            elaboradoPor,
            lineas.Count,
            EstadoGenerado,
            enviadoUtc: null,
            acuseRecibo: null,
            acuseArchivoId: null,
            lineas.ToArray());
    }

    /// <summary>Cuadra y valida una emisión recién generada, pasando de <c>GENERADO</c> a <c>VALIDADO</c> (<c>ES-09</c>).</summary>
    public Resultado<ReporteResu> Validar()
    {
        if (!string.Equals(Estado, EstadoGenerado, StringComparison.Ordinal))
        {
            return Error.Funcional(
                CodigoErrorEstado,
                "Solo una emisión en estado GENERADO puede cuadrarse y validarse.");
        }

        if (Registros != Lineas.Count)
        {
            return Error.Funcional(
                CodigoErrorDatos,
                "El conteo de registros no cuadra con las líneas de operación del reporte RESU.");
        }

        var validacionLineas = ValidarLineas(Lineas, EsNoResu);
        if (validacionLineas.EsFallo)
        {
            return validacionLineas.Error;
        }

        return new ReporteResu(
            ReporteEmitidoId,
            EstructuraId,
            ObligacionId,
            EsNoResu,
            PeriodoContableId,
            FechaCorte,
            Version,
            ReemplazaEmisionId,
            GeneradoUtc,
            ElaboradoPor,
            Registros,
            EstadoValidado,
            EnviadoUtc,
            AcuseRecibo,
            AcuseArchivoId,
            Lineas);
    }

    /// <summary>Registra la firma previa del oficial de cumplimiento pasando de <c>VALIDADO</c> a <c>FIRMADO</c> (<c>ES-09</c>).</summary>
    public Resultado<ReporteResu> Firmar()
    {
        if (!string.Equals(Estado, EstadoValidado, StringComparison.Ordinal))
        {
            return Error.Funcional(
                CodigoErrorEstado,
                "Solo una emisión en estado VALIDADO puede pasar a estado FIRMADO.");
        }

        return ConEstado(EstadoFirmado);
    }

    /// <summary>Marca una emisión como <c>REEMPLAZADO</c> cuando se emite una versión posterior (<c>ES-09</c>).</summary>
    public Resultado<ReporteResu> MarcarReemplazado()
    {
        if (Estado is not (EstadoFirmado or EstadoAceptado or EstadoRechazado))
        {
            return Error.Funcional(
                CodigoErrorReemplazo,
                "Solo una emisión en estado FIRMADO, ACEPTADO o RECHAZADO puede marcarse como REEMPLAZADO.");
        }

        return ConEstado(EstadoReemplazado);
    }

    /// <summary>Registra la subida manual al portal UAFE pasando de <c>VALIDADO</c> o <c>FIRMADO</c> a <c>ENVIADO</c> (<c>ES-09</c>, <c>DEC-43</c>).</summary>
    public Resultado<ReporteResu> RegistrarEnvio(DateTimeOffset enviadoUtc)
    {
        if (Estado is not (EstadoValidado or EstadoFirmado))
        {
            return Error.Funcional(
                CodigoErrorEstado,
                "Solo una emisión en estado VALIDADO puede registrar su envío manual ante la UAFE.");
        }

        if (enviadoUtc == default)
        {
            return Error.Funcional(CodigoErrorEnvio, "La fecha de subida manual al portal UAFE es obligatoria.");
        }

        var fechaEnvio = DateOnly.FromDateTime(enviadoUtc.ToUniversalTime().UtcDateTime);
        if (fechaEnvio < FechaCorte)
        {
            return Error.Funcional(
                CodigoErrorEnvio,
                "La fecha de subida manual no puede ser anterior a la fecha de corte del período.");
        }

        return new ReporteResu(
            ReporteEmitidoId,
            EstructuraId,
            ObligacionId,
            EsNoResu,
            PeriodoContableId,
            FechaCorte,
            Version,
            ReemplazaEmisionId,
            GeneradoUtc,
            ElaboradoPor,
            Registros,
            EstadoEnviado,
            enviadoUtc.ToUniversalTime(),
            AcuseRecibo,
            AcuseArchivoId,
            Lineas);
    }

    /// <summary>
    /// Registra el acuse de recibo o el rechazo del portal UAFE pasando de <c>ENVIADO</c> a
    /// <c>ACEPTADO</c> o <c>RECHAZADO</c> (<c>ES-09</c>, <c>CA-1</c>, <c>CA-4</c>).
    /// </summary>
    public Resultado<ReporteResu> RegistrarAcuse(
        string? acuseRecibo,
        bool rechazado,
        Guid? acuseArchivoId = null)
    {
        if (!string.Equals(Estado, EstadoEnviado, StringComparison.Ordinal))
        {
            return Error.Funcional(
                CodigoErrorEstado,
                "Solo una emisión en estado ENVIADO puede registrar el acuse de recibo o rechazo del portal UAFE.");
        }

        if (acuseArchivoId == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "El identificador del archivo de acuse no puede ser vacío.");
        }

        var acuseValido = TextoObligatorio.Validar(
            acuseRecibo,
            LongitudMaximaAcuse,
            CodigoErrorAcuse,
            "el número de acuse o detalle de rechazo UAFE");
        if (acuseValido.EsFallo)
        {
            return acuseValido.Error;
        }

        return new ReporteResu(
            ReporteEmitidoId,
            EstructuraId,
            ObligacionId,
            EsNoResu,
            PeriodoContableId,
            FechaCorte,
            Version,
            ReemplazaEmisionId,
            GeneradoUtc,
            ElaboradoPor,
            Registros,
            rechazado ? EstadoRechazado : EstadoAceptado,
            EnviadoUtc,
            acuseValido.Valor,
            acuseArchivoId,
            Lineas);
    }

    /// <summary>
    /// Crea una emisión de reemplazo con la versión siguiente para el mismo período y corte (<c>CA-4</c>, <c>ES-09</c>).
    /// Solo se permite reemplazar emisiones en estado <c>FIRMADO</c>, <c>ACEPTADO</c> o <c>RECHAZADO</c>.
    /// </summary>
    public Resultado<ReporteResu> Reemplazar(
        Guid nuevaEmisionId,
        Guid obligacionId,
        DateTimeOffset generadoUtc,
        Guid elaboradoPor,
        IReadOnlyList<LineaOperacionResu> lineas,
        bool esNoResu)
    {
        ArgumentNullException.ThrowIfNull(lineas);

        if (Estado is not (EstadoFirmado or EstadoAceptado or EstadoRechazado))
        {
            return Error.Funcional(
                CodigoErrorReemplazo,
                "Solo puede reemplazarse una emisión en estado FIRMADO, ACEPTADO o RECHAZADO.");
        }

        if (nuevaEmisionId == Guid.Empty || nuevaEmisionId == ReporteEmitidoId)
        {
            return Error.Funcional(CodigoErrorReemplazo, "El identificador de la emisión de reemplazo es inválido.");
        }

        if (obligacionId == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "La obligación normativa RESU o NO_RESU es obligatoria.");
        }

        if (elaboradoPor == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "El usuario elaborador de la emisión de reemplazo es obligatorio.");
        }

        var validacionLineas = ValidarLineas(lineas, esNoResu);
        if (validacionLineas.EsFallo)
        {
            return validacionLineas.Error;
        }

        return new ReporteResu(
            nuevaEmisionId,
            EstructuraId,
            obligacionId,
            esNoResu,
            PeriodoContableId,
            FechaCorte,
            checked(Version + 1),
            ReporteEmitidoId,
            generadoUtc.ToUniversalTime(),
            elaboradoPor,
            lineas.Count,
            EstadoGenerado,
            enviadoUtc: null,
            acuseRecibo: null,
            acuseArchivoId: null,
            lineas.ToArray());
    }

    private ReporteResu ConEstado(string nuevoEstado) =>
        new(
            ReporteEmitidoId,
            EstructuraId,
            ObligacionId,
            EsNoResu,
            PeriodoContableId,
            FechaCorte,
            Version,
            ReemplazaEmisionId,
            GeneradoUtc,
            ElaboradoPor,
            Registros,
            nuevoEstado,
            EnviadoUtc,
            AcuseRecibo,
            AcuseArchivoId,
            Lineas);

    /// <summary>Reconstituye una emisión RESU/NO RESU persistida desde <c>rep_reporte_emitido</c>.</summary>
    public static ReporteResu Reconstituir(
        Guid reporteEmitidoId,
        Guid estructuraId,
        Guid obligacionId,
        bool esNoResu,
        Guid periodoContableId,
        DateOnly fechaCorte,
        int version,
        Guid? reemplazaEmisionId,
        DateTimeOffset generadoUtc,
        Guid elaboradoPor,
        int registros,
        string estado,
        DateTimeOffset? enviadoUtc,
        string? acuseRecibo,
        Guid? acuseArchivoId,
        IReadOnlyList<LineaOperacionResu> lineas) =>
        new(
            reporteEmitidoId,
            estructuraId,
            obligacionId,
            esNoResu,
            periodoContableId,
            fechaCorte,
            version,
            reemplazaEmisionId,
            generadoUtc,
            elaboradoPor,
            registros,
            estado,
            enviadoUtc,
            acuseRecibo,
            acuseArchivoId,
            lineas);

    private static Resultado ValidarLineas(IReadOnlyList<LineaOperacionResu> lineas, bool esNoResu)
    {
        if (esNoResu && lineas.Count > 0)
        {
            return Error.Funcional(
                CodigoErrorDatos,
                "Una constancia NO RESU no puede contener renglones de operaciones.");
        }

        if (!esNoResu && lineas.Count == 0)
        {
            return Error.Funcional(
                CodigoErrorDatos,
                "Un reporte RESU requiere al menos una operación que alcance o supere UMBRAL_RESU.");
        }

        foreach (var linea in lineas)
        {
            if (linea.Linea < 0
                || linea.TransaccionId == Guid.Empty
                || linea.SocioId == Guid.Empty
                || linea.Valor.Centavos <= 0
                || linea.UmbralAplicado.Centavos <= 0)
            {
                return Error.Funcional(
                    CodigoErrorDatos,
                    "Cada renglón del RESU debe referenciar una transacción, un socio y montos positivos.");
            }
        }

        return Resultado.Exito();
    }
}
