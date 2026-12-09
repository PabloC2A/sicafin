using SICAFIN.Dominio.Comun;

using SICAFIN.Dominio.Contabilidad;


namespace SICAFIN.Dominio.Reportes;

/// <summary>Clase del reporte emitido (<c>rep_reporte_emitido.clase</c>).</summary>
public enum ClaseReporteEmitido
{
    Normativo,
    Gerencial,
}

/// <summary>Tipo general del reporte emitido (<c>rep_reporte_emitido.tipo</c>).</summary>
public enum TipoReporteEmitido
{
    Estructura,
    EstadoFinanciero,
    Indicadores,
    Presupuesto,
}

/// <summary>
/// Los cinco estados financieros NIIF/SEPS válidos en V1 (<c>rep_reporte_emitido.tipo_estado</c>, <c>SCRUM-93</c>).
/// Excluye explícitamente <c>BALANCE_SOCIAL</c> y <c>APORTES</c>.
/// </summary>
public enum TipoEstadoFinanciero
{
    SituacionFinanciera,
    Resultados,
    CambiosPatrimonio,
    FlujoEfectivo,
    Notas,
}

/// <summary>Máquina de estados del reporte emitido (<c>ES-09</c>, <c>rep_reporte_emitido.estado</c>).</summary>
public enum EstadoReporteEmitido
{
    Generado,
    Validado,
    Firmado,
    Enviado,
    Aceptado,
    Rechazado,
    Reemplazado,
}

/// <summary>Tipo de renglón dentro de un reporte emitido (<c>rep_reporte_emitido_linea.tipo</c>).</summary>
public enum TipoLineaReporteEmitido
{
    Cuenta,
    Indicador,
    Operacion,
    Cuadre,
}

/// <summary>Resultado de una verificación de cuadre contable (<c>rep_reporte_emitido_linea.resultado</c>).</summary>
public enum ResultadoCuadreLinea
{
    Cuadra,
    NoCuadra,
}

/// <summary>Renglón inmutable de un reporte emitido (<c>rep_reporte_emitido_linea</c>).</summary>
public sealed record LineaReporteEmitido(
    Guid ReporteEmitidoId,
    int Linea,
    TipoLineaReporteEmitido Tipo,
    Guid? CuentaContableId,
    Guid? IndicadorId,
    Guid? ReglaCuadreId,
    Guid? TransaccionId,
    Guid? SocioId,
    long ValorCentavos,
    long? Numerador,
    long? Denominador,
    long? TasaMillonesimas,
    long? ValorContableCentavos,
    long DiferenciaCentavos,
    long? UmbralAplicadoCentavos,
    ResultadoCuadreLinea? ResultadoCuadre)
{
    public static Resultado<LineaReporteEmitido> CrearCuenta(
        Guid reporteEmitidoId,
        int linea,
        Guid cuentaContableId,
        long valorCentavos)
    {
        if (reporteEmitidoId == Guid.Empty)
        {
            return Error.Funcional("E-REP-LINEA-ID", "El identificador del reporte emitido es obligatorio.");
        }

        if (linea < 0)
        {
            return Error.Funcional("E-REP-LINEA-ORDEN", "El número de línea debe ser mayor o igual a cero.");
        }

        if (cuentaContableId == Guid.Empty)
        {
            return Error.Funcional("E-REP-LINEA-CUENTA", "La cuenta contable es obligatoria para un renglón de cuenta.");
        }

        return new LineaReporteEmitido(
            reporteEmitidoId,
            linea,
            TipoLineaReporteEmitido.Cuenta,
            cuentaContableId,
            null,
            null,
            null,
            null,
            valorCentavos,
            null,
            null,
            null,
            null,
            0L,
            null,
            null);
    }

    public static Resultado<LineaReporteEmitido> CrearCuadre(
        Guid reporteEmitidoId,
        int linea,
        Guid reglaCuadreId,
        long valorReportadoCentavos,
        long valorContableCentavos,
        long toleranciaCentavos)
    {
        if (reporteEmitidoId == Guid.Empty)
        {
            return Error.Funcional("E-REP-LINEA-ID", "El identificador del reporte emitido es obligatorio.");
        }

        if (linea < 0)
        {
            return Error.Funcional("E-REP-LINEA-ORDEN", "El número de línea debe ser mayor o igual a cero.");
        }

        if (reglaCuadreId == Guid.Empty)
        {
            return Error.Funcional("E-REP-LINEA-REGLA", "La regla de cuadre es obligatoria para un renglón de cuadre.");
        }

        var diferencia = checked(valorReportadoCentavos - valorContableCentavos);
        var cuadra = Math.Abs(diferencia) <= Math.Abs(toleranciaCentavos);

        return new LineaReporteEmitido(
            reporteEmitidoId,
            linea,
            TipoLineaReporteEmitido.Cuadre,
            null,
            null,
            reglaCuadreId,
            null,
            null,
            valorReportadoCentavos,
            null,
            null,
            null,
            valorContableCentavos,
            diferencia,
            null,
            cuadra ? ResultadoCuadreLinea.Cuadra : ResultadoCuadreLinea.NoCuadra);
    }

    public string TipoComoTexto() => Tipo switch
    {
        TipoLineaReporteEmitido.Cuenta => "CUENTA",
        TipoLineaReporteEmitido.Indicador => "INDICADOR",
        TipoLineaReporteEmitido.Operacion => "OPERACION",
        TipoLineaReporteEmitido.Cuadre => "CUADRE",
        _ => throw new InvalidOperationException($"Tipo de línea no soportado: {Tipo}."),
    };

    public string? ResultadoComoTexto() => ResultadoCuadre switch
    {
        ResultadoCuadreLinea.Cuadra => "CUADRA",
        ResultadoCuadreLinea.NoCuadra => "NO_CUADRA",
        null => null,
        _ => throw new InvalidOperationException($"Resultado de cuadre no soportado: {ResultadoCuadre}."),
    };
}

/// <summary>
/// Raíz de agregado de emisión de estado financiero NIIF/SEPS o estructura regulatoria
/// (<c>rep_reporte_emitido</c>, <c>ES-09</c>, <c>SCRUM-93</c>, <c>SCRUM-92</c>).
/// </summary>
public sealed class ReporteEmitido
{
    public const int LongitudMaximaAcuse = 200;

    private static readonly IReadOnlyList<TipoEstadoFinanciero> JuegoCompletoEstados =
    [
        TipoEstadoFinanciero.SituacionFinanciera,
        TipoEstadoFinanciero.Resultados,
        TipoEstadoFinanciero.CambiosPatrimonio,
        TipoEstadoFinanciero.FlujoEfectivo,
        TipoEstadoFinanciero.Notas,
    ];

    private readonly List<LineaReporteEmitido> _lineas;

    private ReporteEmitido(
        Guid reporteEmitidoId,
        ClaseReporteEmitido clase,
        TipoReporteEmitido tipo,
        Guid? estructuraId,
        TipoEstadoFinanciero? tipoEstado,
        Guid? obligacionId,
        Guid periodoContableId,
        DateOnly fechaCorte,
        int version,
        Guid? reemplazaEmisionId,
        DateTimeOffset generadoUtc,
        Guid elaboradoPor,
        int registros,
        bool esCargaInicial,
        Guid? archivoId,
        Guid? firmadoContador,
        Guid? firmadoRepresentante,
        Guid? sesionId,
        EstadoReporteEmitido estado,
        DateTimeOffset? enviadoUtc,
        string? acuseRecibo,
        Guid? acuseArchivoId,
        IEnumerable<LineaReporteEmitido>? lineas)
    {
        ReporteEmitidoId = reporteEmitidoId;
        Clase = clase;
        Tipo = tipo;
        EstructuraId = estructuraId;
        TipoEstado = tipoEstado;
        ObligacionId = obligacionId;
        PeriodoContableId = periodoContableId;
        FechaCorte = fechaCorte;
        Version = version;
        ReemplazaEmisionId = reemplazaEmisionId;
        GeneradoUtc = generadoUtc;
        ElaboradoPor = elaboradoPor;
        Registros = registros;
        EsCargaInicial = esCargaInicial;
        ArchivoId = archivoId;
        FirmadoContador = firmadoContador;
        FirmadoRepresentante = firmadoRepresentante;
        SesionId = sesionId;
        Estado = estado;
        EnviadoUtc = enviadoUtc;
        AcuseRecibo = acuseRecibo;
        AcuseArchivoId = acuseArchivoId;
        _lineas = lineas is null ? [] : [.. lineas];
    }

    /// <summary>Los 5 estados financieros NIIF/SEPS obligatorios en V1.</summary>
    public static IReadOnlyList<TipoEstadoFinanciero> EstadosFinancierosObligatorios => JuegoCompletoEstados;

    public Guid ReporteEmitidoId { get; }

    public ClaseReporteEmitido Clase { get; }

    public TipoReporteEmitido Tipo { get; }

    public Guid? EstructuraId { get; }

    public TipoEstadoFinanciero? TipoEstado { get; }

    public Guid? ObligacionId { get; }

    public Guid PeriodoContableId { get; }

    public DateOnly FechaCorte { get; }

    public int Version { get; }

    public Guid? ReemplazaEmisionId { get; }

    public DateTimeOffset GeneradoUtc { get; }

    public Guid ElaboradoPor { get; }

    public int Registros { get; }

    public bool EsCargaInicial { get; }

    public Guid? ArchivoId { get; }

    public Guid? FirmadoContador { get; private set; }

    public Guid? FirmadoRepresentante { get; private set; }

    public Guid? SesionId { get; }

    public EstadoReporteEmitido Estado { get; private set; }

    public DateTimeOffset? EnviadoUtc { get; private set; }

    public string? AcuseRecibo { get; private set; }

    public Guid? AcuseArchivoId { get; private set; }

    public IReadOnlyList<LineaReporteEmitido> Lineas => _lineas.AsReadOnly();

    /// <summary>Crea una emisión nueva de estado financiero en estado <c>GENERADO</c> sin firmantes.</summary>
    public static Resultado<ReporteEmitido> CrearEstadoFinanciero(
        TipoEstadoFinanciero tipoEstado,
        Guid periodoContableId,
        DateOnly fechaCorte,
        Guid elaboradoPor,
        DateTimeOffset generadoUtc,
        int registros,
        Guid? reemplazaEmisionId = null,
        int version = 1,
        Guid? obligacionId = null,
        Guid? archivoId = null,
        Guid? reporteEmitidoId = null)
    {
        var id = reporteEmitidoId ?? Guid.CreateVersion7();
        if (id == Guid.Empty)
        {
            return Error.Funcional("E-REP-ID", "El identificador del reporte emitido es obligatorio.");
        }

        if (periodoContableId == Guid.Empty)
        {
            return Error.Funcional("E-REP-PERIODO", "El período contable es obligatorio.");
        }

        if (elaboradoPor == Guid.Empty)
        {
            return Error.Funcional("E-REP-ELABORADOR", "El usuario que elabora la emisión es obligatorio.");
        }

        if (registros < 0)
        {
            return Error.Funcional("E-REP-REGISTROS", "La cantidad de registros debe ser mayor o igual a cero.");
        }

        if ((reemplazaEmisionId is null && version != 1) || (reemplazaEmisionId is not null && version <= 1))
        {
            return Error.Funcional("E-REP-008", "El reemplazo debe corresponder al mismo reporte, al mismo corte y a la siguiente versión.");
        }

        if (reemplazaEmisionId == id)
        {
            return Error.Funcional("E-REP-008", "Una emisión no puede reemplazarse a sí misma.");
        }

        return new ReporteEmitido(
            id,
            ClaseReporteEmitido.Normativo,
            TipoReporteEmitido.EstadoFinanciero,
            null,
            tipoEstado,
            obligacionId,
            periodoContableId,
            fechaCorte,
            version,
            reemplazaEmisionId,
            generadoUtc.ToUniversalTime(),
            elaboradoPor,
            registros,
            false,
            archivoId,
            null,
            null,
            null,
            EstadoReporteEmitido.Generado,
            null,
            null,
            null,
            null);
    }

    /// <summary>Crea una emisión nueva de estructura regulatoria (B11/D01/S01/C01/C02/OF01) en estado <c>GENERADO</c>.</summary>
    public static Resultado<ReporteEmitido> CrearEstructura(
        Guid estructuraId,
        Guid periodoContableId,
        DateOnly fechaCorte,
        Guid elaboradoPor,
        DateTimeOffset generadoUtc,
        int registros,
        bool esCargaInicial = false,
        Guid? reemplazaEmisionId = null,
        int version = 1,
        Guid? obligacionId = null,
        Guid? archivoId = null,
        Guid? reporteEmitidoId = null)
    {
        var id = reporteEmitidoId ?? Guid.CreateVersion7();
        if (id == Guid.Empty)
        {
            return Error.Funcional("E-REP-ID", "El identificador del reporte emitido es obligatorio.");
        }

        if (estructuraId == Guid.Empty)
        {
            return Error.Funcional("E-REP-ESTRUCTURA", "La estructura de reporte es obligatoria.");
        }

        if (periodoContableId == Guid.Empty)
        {
            return Error.Funcional("E-REP-PERIODO", "El período contable es obligatorio.");
        }

        if (elaboradoPor == Guid.Empty)
        {
            return Error.Funcional("E-REP-ELABORADOR", "El usuario que elabora la estructura es obligatorio.");
        }

        if (registros < 0)
        {
            return Error.Funcional("E-REP-REGISTROS", "La cantidad de registros debe ser mayor o igual a cero.");
        }

        if ((reemplazaEmisionId is null && version != 1) || (reemplazaEmisionId is not null && version <= 1))
        {
            return Error.Funcional("E-REP-008", "El reemplazo debe corresponder al mismo reporte, al mismo corte y a la siguiente versión.");
        }

        if (reemplazaEmisionId == id)
        {
            return Error.Funcional("E-REP-008", "Una emisión no puede reemplazarse a sí misma.");
        }

        return new ReporteEmitido(
            id,
            ClaseReporteEmitido.Normativo,
            TipoReporteEmitido.Estructura,
            estructuraId,
            null,
            obligacionId,
            periodoContableId,
            fechaCorte,
            version,
            reemplazaEmisionId,
            generadoUtc.ToUniversalTime(),
            elaboradoPor,
            registros,
            esCargaInicial,
            archivoId,
            null,
            null,
            null,
            EstadoReporteEmitido.Generado,
            null,
            null,
            null,
            null);
    }

    public static ReporteEmitido Reconstruir(
        Guid reporteEmitidoId,
        ClaseReporteEmitido clase,
        TipoReporteEmitido tipo,
        Guid? estructuraId,
        TipoEstadoFinanciero? tipoEstado,
        Guid? obligacionId,
        Guid periodoContableId,
        DateOnly fechaCorte,
        int version,
        Guid? reemplazaEmisionId,
        DateTimeOffset generadoUtc,
        Guid elaboradoPor,
        int registros,
        bool esCargaInicial,
        Guid? archivoId,
        Guid? firmadoContador,
        Guid? firmadoRepresentante,
        Guid? sesionId,
        EstadoReporteEmitido estado,
        DateTimeOffset? enviadoUtc,
        string? acuseRecibo,
        Guid? acuseArchivoId,
        IEnumerable<LineaReporteEmitido>? lineas = null) =>
        new(
            reporteEmitidoId,
            clase,
            tipo,
            estructuraId,
            tipoEstado,
            obligacionId,
            periodoContableId,
            fechaCorte,
            version,
            reemplazaEmisionId,
            generadoUtc,
            elaboradoPor,
            registros,
            esCargaInicial,
            archivoId,
            firmadoContador,
            firmadoRepresentante,
            sesionId,
            estado,
            enviadoUtc,
            acuseRecibo,
            acuseArchivoId,
            lineas);

    /// <summary>Agrega un renglón solo mientras la emisión está en estado <c>GENERADO</c> (<c>E-REP-001</c>).</summary>
    public Resultado AgregarRenglon(LineaReporteEmitido linea)
    {
        ArgumentNullException.ThrowIfNull(linea);

        if (Estado != EstadoReporteEmitido.Generado)
        {
            return Error.Funcional("E-REP-001", "Solo se pueden agregar líneas a un reporte recién generado.");
        }

        if (linea.ReporteEmitidoId != ReporteEmitidoId)
        {
            return Error.Funcional("E-REP-LINEA-ID", "La línea no corresponde a esta emisión de reporte.");
        }

        _lineas.Add(linea);
        return Resultado.Exito();
    }

    /// <summary>Valida la emisión (<c>GENERADO -> VALIDADO</c>) verificando que no existan cuadres con <c>NO_CUADRA</c> (<c>E-REP-006</c>).</summary>
    public Resultado Validar()
    {
        if (Estado != EstadoReporteEmitido.Generado)
        {
            return Error.Funcional("E-REP-004", "Solo se puede validar una emisión en estado GENERADO.");
        }

        if (_lineas.Exists(static l => l.Tipo == TipoLineaReporteEmitido.Cuadre && l.ResultadoCuadre == ResultadoCuadreLinea.NoCuadra))
        {
            return Error.Funcional("E-REP-006", "El reporte presenta diferencias con la contabilidad. Revise los valores antes de validarlo.");
        }

        Estado = EstadoReporteEmitido.Validado;
        return Resultado.Exito();
    }

    /// <summary>
    /// Registra los firmantes manuales del estado financiero (<c>VALIDADO -> FIRMADO</c>, <c>E-REP-003</c>, <c>E-REP-005</c>, <c>DEC-54</c>).
    /// Nunca aprueba el estado financiero: la aprobación corresponde al órgano de gobierno en <c>CU-D8.5</c>.
    /// </summary>
    public Resultado Firmar(
        Guid contadorUsuarioId,
        Guid contadorPersonaId,
        Guid representanteDignatarioId,
        Guid representantePersonaId)
    {
        if (Tipo != TipoReporteEmitido.EstadoFinanciero)
        {
            return Error.Funcional("E-REP-004", "Solo los estados financieros se firman mediante este flujo.");
        }

        if (Estado is not EstadoReporteEmitido.Validado)
        {
            return Estado is EstadoReporteEmitido.Firmado or EstadoReporteEmitido.Reemplazado
                ? Error.Funcional("E-REP-005", "El reporte ya está firmado y no puede cambiar de firmantes.")
                : Error.Funcional("E-REP-004", "El estado financiero debe estar en estado VALIDADO para firmarse.");
        }

        if (contadorUsuarioId == Guid.Empty || representanteDignatarioId == Guid.Empty)
        {
            return Error.Funcional("E-REP-FIRMANTES", "Se requieren el contador y el representante legal para firmar el estado financiero.");
        }

        if (contadorPersonaId == Guid.Empty || representantePersonaId == Guid.Empty || contadorPersonaId == representantePersonaId)
        {
            return Error.Funcional("E-REP-003", "El contador y el representante legal que firman deben ser personas distintas.");
        }

        FirmadoContador = contadorUsuarioId;
        FirmadoRepresentante = representanteDignatarioId;
        Estado = EstadoReporteEmitido.Firmado;
        return Resultado.Exito();
    }

    /// <summary>Registra el envío manual al portal del ente (<c>VALIDADO -> ENVIADO</c>, <c>E-REP-007</c>, <c>DEC-43</c>).</summary>
    public Resultado RegistrarEnvio(DateTimeOffset enviadoUtc, bool estructuraRequeridaAceptada)
    {
        if (Estado != EstadoReporteEmitido.Validado)
        {
            return Error.Funcional("E-REP-004", "Solo se puede registrar el envío de una emisión en estado VALIDADO.");
        }

        if (!estructuraRequeridaAceptada)
        {
            return Error.Funcional("E-REP-007", "Falta la aceptación de la estructura requerida del mismo corte antes de enviar esta.");
        }

        EnviadoUtc = enviadoUtc.ToUniversalTime();
        Estado = EstadoReporteEmitido.Enviado;
        return Resultado.Exito();
    }

    /// <summary>Registra el acuse del portal del ente (<c>ENVIADO -> ACEPTADO | RECHAZADO</c>).</summary>
    public Resultado RegistrarAcuse(bool aceptado, string acuseRecibo, Guid? acuseArchivoId = null)
    {
        if (Estado != EstadoReporteEmitido.Enviado)
        {
            return Error.Funcional("E-REP-004", "Solo se puede registrar el acuse de una emisión en estado ENVIADO.");
        }

        var acuseLimpio = acuseRecibo?.Trim() ?? string.Empty;
        if (acuseLimpio.Length == 0 || acuseLimpio.Length > LongitudMaximaAcuse)
        {
            return Error.Funcional("E-REP-ACUSE", $"El número o referencia de acuse de recibo es obligatorio y admite hasta {LongitudMaximaAcuse} caracteres.");
        }

        AcuseRecibo = acuseLimpio;
        AcuseArchivoId = acuseArchivoId;
        Estado = aceptado ? EstadoReporteEmitido.Aceptado : EstadoReporteEmitido.Rechazado;
        return Resultado.Exito();
    }

    /// <summary>Valida si esta emisión puede ser reemplazada por una nueva versión (<c>E-REP-004</c>, <c>E-REP-008</c>).</summary>
    public Resultado VerificarReemplazable()
    {
        if (Estado is not (EstadoReporteEmitido.Firmado or EstadoReporteEmitido.Aceptado or EstadoReporteEmitido.Rechazado))
        {
            return Error.Funcional("E-REP-004", "Solo se puede reemplazar una emisión en estado FIRMADO, ACEPTADO o RECHAZADO.");
        }

        return Resultado.Exito();
    }

    public string ClaseComoTexto() => Clase switch
    {
        ClaseReporteEmitido.Normativo => "NORMATIVO",
        ClaseReporteEmitido.Gerencial => "GERENCIAL",
        _ => throw new InvalidOperationException($"Clase no soportada: {Clase}."),
    };

    public string TipoComoTexto() => Tipo switch
    {
        TipoReporteEmitido.Estructura => "ESTRUCTURA",
        TipoReporteEmitido.EstadoFinanciero => "ESTADO_FINANCIERO",
        TipoReporteEmitido.Indicadores => "INDICADORES",
        TipoReporteEmitido.Presupuesto => "PRESUPUESTO",
        _ => throw new InvalidOperationException($"Tipo no soportado: {Tipo}."),
    };

    public string? TipoEstadoComoTexto() => TipoEstado switch
    {
        TipoEstadoFinanciero.SituacionFinanciera => "SITUACION_FINANCIERA",
        TipoEstadoFinanciero.Resultados => "RESULTADOS",
        TipoEstadoFinanciero.CambiosPatrimonio => "CAMBIOS_PATRIMONIO",
        TipoEstadoFinanciero.FlujoEfectivo => "FLUJO_EFECTIVO",
        TipoEstadoFinanciero.Notas => "NOTAS",
        null => null,
        _ => throw new InvalidOperationException($"Tipo de estado financiero no soportado: {TipoEstado}."),
    };

    public string EstadoComoTexto() => Estado switch
    {
        EstadoReporteEmitido.Generado => "GENERADO",
        EstadoReporteEmitido.Validado => "VALIDADO",
        EstadoReporteEmitido.Firmado => "FIRMADO",
        EstadoReporteEmitido.Enviado => "ENVIADO",
        EstadoReporteEmitido.Aceptado => "ACEPTADO",
        EstadoReporteEmitido.Rechazado => "RECHAZADO",
        EstadoReporteEmitido.Reemplazado => "REEMPLAZADO",
        _ => throw new InvalidOperationException($"Estado no soportado: {Estado}."),
    };

    /// <summary>Parsea uno de los 5 tipos de estados financieros NIIF/SEPS válidos en V1.</summary>
    public static Resultado<TipoEstadoFinanciero> ParsearTipoEstadoFinanciero(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            return Error.Funcional("E-REP-TIPO-ESTADO", "El tipo de estado financiero es obligatorio.");
        }

        return texto.Trim().ToUpperInvariant() switch
        {
            "SITUACION_FINANCIERA" => TipoEstadoFinanciero.SituacionFinanciera,
            "RESULTADOS" => TipoEstadoFinanciero.Resultados,
            "CAMBIOS_PATRIMONIO" => TipoEstadoFinanciero.CambiosPatrimonio,
            "FLUJO_EFECTIVO" => TipoEstadoFinanciero.FlujoEfectivo,
            "NOTAS" => TipoEstadoFinanciero.Notas,
            "BALANCE_SOCIAL" or "APORTES" => Error.Funcional(
                "E-REP-TIPO-ESTADO",
                "El tipo solicitado está excluido del juego de 5 estados financieros NIIF/SEPS vigentes en V1."),
            _ => Error.Funcional(
                "E-REP-TIPO-ESTADO",
                "El tipo de estado financiero debe ser SITUACION_FINANCIERA, RESULTADOS, CAMBIOS_PATRIMONIO, FLUJO_EFECTIVO o NOTAS."),
        };
    }

    public static Resultado<EstadoReporteEmitido> ParsearEstado(string? texto) =>
        (texto?.Trim().ToUpperInvariant()) switch
        {
            "GENERADO" => EstadoReporteEmitido.Generado,
            "VALIDADO" => EstadoReporteEmitido.Validado,
            "FIRMADO" => EstadoReporteEmitido.Firmado,
            "ENVIADO" => EstadoReporteEmitido.Enviado,
            "ACEPTADO" => EstadoReporteEmitido.Aceptado,
            "RECHAZADO" => EstadoReporteEmitido.Rechazado,
            "REEMPLAZADO" => EstadoReporteEmitido.Reemplazado,
            _ => Error.Funcional(
                "E-REP-ESTADO",
                "El estado del reporte emitido no es válido."),
        };

    public static Resultado<TipoReporteEmitido> ParsearTipo(string? texto) =>
        (texto?.Trim().ToUpperInvariant()) switch
        {
            "ESTRUCTURA" => TipoReporteEmitido.Estructura,
            "ESTADO_FINANCIERO" => TipoReporteEmitido.EstadoFinanciero,
            "INDICADORES" => TipoReporteEmitido.Indicadores,
            "PRESUPUESTO" => TipoReporteEmitido.Presupuesto,
            _ => Error.Funcional(
                "E-REP-TIPO",
                "El tipo de reporte emitido no es válido."),
        };

    public static Resultado<ClaseReporteEmitido> ParsearClase(string? texto) =>
        (texto?.Trim().ToUpperInvariant()) switch
        {
            "GERENCIAL" => ClaseReporteEmitido.Gerencial,
            "NORMATIVO" => ClaseReporteEmitido.Normativo,
            _ => Error.Funcional(
                "E-REP-CLASE",
                "La clase del reporte emitido debe ser NORMATIVO o GERENCIAL."),
        };
}
