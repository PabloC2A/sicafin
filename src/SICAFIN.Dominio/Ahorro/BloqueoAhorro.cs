using SICAFIN.Dominio.Comun;


namespace SICAFIN.Dominio.Ahorro;

/// <summary>Tipos válidos de bloqueo de ahorro (<c>aho_bloqueo_ahorro.tipo</c>).</summary>
public enum TipoBloqueoAhorro
{
    /// <summary>Encaje vinculado a una operación de crédito.</summary>
    EncajeCredito,

    /// <summary>Garantía retenida por fianza de crédito.</summary>
    Garante,

    /// <summary>Retención o inmovilización por orden judicial (<c>JUDICIAL</c>).</summary>
    Judicial,

    /// <summary>Inmovilización de fondos ordenada por la UAFE (<c>RETENCION_PLA</c>, Ley de Lavado Art. 17.3).</summary>
    RetencionPla,
}

/// <summary>Estados válidos de un bloqueo de ahorro (<c>aho_bloqueo_ahorro.estado</c>).</summary>
public enum EstadoBloqueoAhorro
{
    /// <summary>Medida activa que afecta el saldo disponible o la operatividad de la cuenta.</summary>
    Vigente,

    /// <summary>Medida levantada con fecha de cierre y respaldo normativo.</summary>
    Liberado,
}

/// <summary>
/// Entidad de dominio <c>BloqueoAhorro</c> (<c>aho_bloqueo_ahorro</c>; <c>N-09</c>):
/// modela retenciones judiciales, inmovilizaciones ordenadas por la UAFE y bloqueos de crédito,
/// garantizando que ninguna retención PLA o judicial se cree sin orden escrita expresa.
/// </summary>
public sealed class BloqueoAhorro
{
    /// <summary>Longitud máxima de números de orden, autoridad, ratificación y levantamiento.</summary>
    public const int LongitudMaximaTextoOrden = 200;

    /// <summary>Autoridad canónica para retenciones de prevención de lavado (<c>RETENCION_PLA</c>).</summary>
    public const string AutoridadUafe = "UAFE";

    private BloqueoAhorro(
        Guid bloqueoId,
        Guid? cuentaAhorroId,
        TipoBloqueoAhorro tipo,
        Guid? creditoId,
        Dinero valor,
        DateOnly desde,
        DateOnly? hasta,
        EstadoBloqueoAhorro estado,
        string? ordenNumero,
        string? ordenAutoridad,
        DateTimeOffset? ordenRecibidaEnUtc,
        string? ratificacionNumero,
        string? levantamientoNumero,
        Guid? archivoId = null)
    {
        BloqueoId = bloqueoId;
        CuentaAhorroId = cuentaAhorroId;
        Tipo = tipo;
        CreditoId = creditoId;
        Valor = valor;
        Desde = desde;
        Hasta = hasta;
        Estado = estado;
        OrdenNumero = ordenNumero;
        OrdenAutoridad = ordenAutoridad;
        OrdenRecibidaEnUtc = ordenRecibidaEnUtc;
        RatificacionNumero = ratificacionNumero;
        LevantamientoNumero = levantamientoNumero;
        ArchivoId = archivoId;
    }

    /// <summary>Identificador único del bloqueo (<c>aho_bloqueo_ahorro.bloqueo_id</c>).</summary>
    public Guid BloqueoId { get; }

    /// <summary>Identificador de la cuenta de ahorro afectada.</summary>
    public Guid? CuentaAhorroId { get; }

    /// <summary>Tipo de bloqueo de ahorro.</summary>
    public TipoBloqueoAhorro Tipo { get; }

    /// <summary>Crédito asociado cuando el tipo es <c>ENCAJE_CREDITO</c> o <c>GARANTE</c>.</summary>
    public Guid? CreditoId { get; }

    /// <summary>Valor retenido en centavos (<c>long</c>); cero cuando corresponde únicamente a inmovilización total de cuenta.</summary>
    public Dinero Valor { get; private set; }

    /// <summary>Fecha operativa de inicio de vigencia del bloqueo.</summary>
    public DateOnly Desde { get; }

    /// <summary>Fecha operativa de levantamiento del bloqueo (<c>null</c> mientras está vigente).</summary>
    public DateOnly? Hasta { get; private set; }

    /// <summary>Estado vigente del bloqueo (<c>VIGENTE</c> o <c>LIBERADO</c>).</summary>
    public EstadoBloqueoAhorro Estado { get; private set; }

    /// <summary>Número oficial de la orden emitida por juez o UAFE.</summary>
    public string? OrdenNumero { get; }

    /// <summary>Archivo digital del oficio o respaldo de bloqueo (<c>cmp_archivo_digital.archivo_id</c>).</summary>
    public Guid? ArchivoId { get; }

    /// <summary>Autoridad emisora de la orden (<c>UAFE</c> o autoridad judicial).</summary>
    public string? OrdenAutoridad { get; }

    /// <summary>Fecha y hora UTC de recepción escrita de la orden.</summary>
    public DateTimeOffset? OrdenRecibidaEnUtc { get; }

    /// <summary>Número de orden judicial que ratifica o modifica una medida <c>RETENCION_PLA</c> de la UAFE.</summary>
    public string? RatificacionNumero { get; private set; }

    /// <summary>Número de orden judicial que levanta o ordena trasladar la retención.</summary>
    public string? LevantamientoNumero { get; private set; }

    /// <summary>
    /// Registra una medida de tipo <c>JUDICIAL</c> respaldada por una orden escrita de autoridad competente.
    /// </summary>
    public static Resultado<BloqueoAhorro> CrearOrdenJudicial(
        Guid bloqueoId,
        Guid cuentaAhorroId,
        Dinero valor,
        DateOnly desde,
        string ordenNumero,
        string ordenAutoridad,
        DateTimeOffset ordenRecibidaEnUtc,
        Guid? archivoId = null)
    {
        var validacionComun = ValidarCamposOrden(
            bloqueoId,
            cuentaAhorroId,
            valor,
            desde,
            ordenNumero,
            ordenAutoridad,
            ordenRecibidaEnUtc);
        if (validacionComun.EsFallo)
        {
            return validacionComun.Error;
        }

        if (archivoId == Guid.Empty)
        {
            return Error.Funcional("E-CMP-ARCHIVO-ID", "El identificador del archivo digital de respaldo no puede ser vacío.");
        }

        return new BloqueoAhorro(
            bloqueoId,
            cuentaAhorroId,
            TipoBloqueoAhorro.Judicial,
            creditoId: null,
            valor,
            desde,
            hasta: null,
            EstadoBloqueoAhorro.Vigente,
            ordenNumero.Trim(),
            ordenAutoridad.Trim(),
            ordenRecibidaEnUtc.ToUniversalTime(),
            ratificacionNumero: null,
            levantamientoNumero: null,
            archivoId);
    }

    /// <summary>
    /// Registra una retención preventiva <c>RETENCION_PLA</c> exclusivamente ante una orden escrita de la UAFE
    /// (Ley de Lavado Art. 17.3; <c>N-09</c>).
    /// </summary>
    public static Resultado<BloqueoAhorro> CrearRetencionUafe(
        Guid bloqueoId,
        Guid cuentaAhorroId,
        Dinero valor,
        DateOnly desde,
        string ordenNumero,
        string ordenAutoridad,
        DateTimeOffset ordenRecibidaEnUtc,
        Guid? archivoId = null)
    {
        var validacionComun = ValidarCamposOrden(
            bloqueoId,
            cuentaAhorroId,
            valor,
            desde,
            ordenNumero,
            ordenAutoridad,
            ordenRecibidaEnUtc);
        if (validacionComun.EsFallo)
        {
            return validacionComun.Error;
        }

        if (archivoId == Guid.Empty)
        {
            return Error.Funcional("E-CMP-ARCHIVO-ID", "El identificador del archivo digital de respaldo no puede ser vacío.");
        }

        var autoridadLimpia = ordenAutoridad.Trim();
        if (!string.Equals(autoridadLimpia, AutoridadUafe, StringComparison.OrdinalIgnoreCase))
        {
            return Error.Funcional(
                "E-AHO-ORDEN-AUTORIDAD-UAFE",
                "Una retención RETENCION_PLA solo puede registrarse por orden escrita de la autoridad UAFE (Ley de Lavado Art. 17.3, N-09).");
        }

        return new BloqueoAhorro(
            bloqueoId,
            cuentaAhorroId,
            TipoBloqueoAhorro.RetencionPla,
            creditoId: null,
            valor,
            desde,
            hasta: null,
            EstadoBloqueoAhorro.Vigente,
            ordenNumero.Trim(),
            AutoridadUafe,
            ordenRecibidaEnUtc.ToUniversalTime(),
            ratificacionNumero: null,
            levantamientoNumero: null,
            archivoId);
    }

    /// <summary>
    /// Registra un bloqueo de crédito (<c>ENCAJE_CREDITO</c> o <c>GARANTE</c>), rechazando cualquier dato
    /// propio de órdenes judiciales o UAFE.
    /// </summary>
    public static Resultado<BloqueoAhorro> CrearBloqueoCredito(
        Guid bloqueoId,
        Guid cuentaAhorroId,
        TipoBloqueoAhorro tipo,
        Guid? creditoId,
        Dinero valor,
        DateOnly desde,
        string? ordenNumero = null,
        string? ordenAutoridad = null,
        DateTimeOffset? ordenRecibidaEnUtc = null,
        string? ratificacionNumero = null,
        string? levantamientoNumero = null)
    {
        if (bloqueoId == Guid.Empty || cuentaAhorroId == Guid.Empty)
        {
            return Error.Funcional("E-AHO-BLOQUEO-ID", "El identificador del bloqueo y de la cuenta de ahorro son obligatorios.");
        }

        if (tipo is not (TipoBloqueoAhorro.EncajeCredito or TipoBloqueoAhorro.Garante))
        {
            return Error.Funcional("E-AHO-TIPO-BLOQUEO", "El tipo indicado no corresponde a un bloqueo crediticio.");
        }

        if (creditoId == Guid.Empty)
        {
            return Error.Funcional("E-AHO-BLOQUEO-CREDITO", "El identificador del crédito asociado al bloqueo no puede ser vacío.");
        }

        if (valor.Centavos <= 0 || valor.Centavos > CuentaAhorro.MontoMaximoCentavos)
        {
            return Error.Funcional("E-AHO-MONTO-INVALIDO", "El monto del bloqueo crediticio debe ser mayor que cero y no superar el máximo permitido.");
        }

        if (desde == default)
        {
            return Error.Funcional("E-AHO-FECHA-INVALIDA", "La fecha de inicio del bloqueo es obligatoria.");
        }

        if (!string.IsNullOrWhiteSpace(ordenNumero)
            || !string.IsNullOrWhiteSpace(ordenAutoridad)
            || ordenRecibidaEnUtc.HasValue
            || !string.IsNullOrWhiteSpace(ratificacionNumero)
            || !string.IsNullOrWhiteSpace(levantamientoNumero))
        {
            return Error.Funcional(
                "E-AHO-DATOS-ORDEN-PROHIBIDOS",
                "Los bloqueos de encaje o de garante no admiten datos de orden judicial, ratificación ni levantamiento.");
        }

        return new BloqueoAhorro(
            bloqueoId,
            cuentaAhorroId,
            tipo,
            creditoId,
            valor,
            desde,
            hasta: null,
            EstadoBloqueoAhorro.Vigente,
            ordenNumero: null,
            ordenAutoridad: null,
            ordenRecibidaEnUtc: null,
            ratificacionNumero: null,
            levantamientoNumero: null);
    }

    /// <summary>
    /// Ratifica o modifica el monto de una retención preventiva <c>RETENCION_PLA</c> mediante orden judicial.
    /// </summary>
    public Resultado RatificarOModificar(string ratificacionNumero, Dinero? nuevoMonto = null)
    {
        if (Tipo != TipoBloqueoAhorro.RetencionPla)
        {
            return Error.Funcional(
                "E-AHO-RATIFICACION-SOLO-UAFE",
                "Solo una medida RETENCION_PLA ordenada por la UAFE admite número de ratificación judicial.");
        }

        if (Estado != EstadoBloqueoAhorro.Vigente)
        {
            return Error.Funcional(
                "E-AHO-BLOQUEO-YA-LIBERADO",
                "No se puede ratificar una medida de retención que ya fue liberada.");
        }

        if (string.IsNullOrWhiteSpace(ratificacionNumero) || ratificacionNumero.Trim().Length > LongitudMaximaTextoOrden)
        {
            return Error.Funcional(
                "E-AHO-RATIFICACION-REQUERIDA",
                "El número de la orden judicial de ratificación es obligatorio y no debe superar 200 caracteres.");
        }

        var numeroLimpio = ratificacionNumero.Trim();

        if (nuevoMonto is { } monto)
        {
            if (monto.Centavos <= 0 || monto.Centavos > CuentaAhorro.MontoMaximoCentavos)
            {
                return Error.Funcional(
                    "E-AHO-MONTO-INVALIDO",
                    "El monto modificado por el juez debe ser mayor que cero y no superar el máximo permitido.");
            }

            Valor = monto;
        }

        RatificacionNumero = numeroLimpio;
        return Resultado.Exito();
    }

    /// <summary>
    /// Libera el bloqueo vigente en la fecha operativa dada, exigiendo <paramref name="levantamientoNumero"/>
    /// para medidas <c>JUDICIAL</c> o <c>RETENCION_PLA</c>.
    /// </summary>
    public Resultado Liberar(string? levantamientoNumero, DateOnly fechaLiberacion)
    {
        if (Estado == EstadoBloqueoAhorro.Liberado)
        {
            return Error.Funcional(
                "E-AHO-BLOQUEO-YA-LIBERADO",
                "La medida de bloqueo o retención ya se encuentra liberada.");
        }

        if (fechaLiberacion == default || fechaLiberacion < Desde)
        {
            return Error.Funcional(
                "E-AHO-FECHA-INVALIDA",
                "La fecha de levantamiento no puede ser anterior a la fecha de inicio de la medida.");
        }

        var levantamientoLimpio = string.IsNullOrWhiteSpace(levantamientoNumero)
            ? null
            : levantamientoNumero.Trim();

        if (Tipo is TipoBloqueoAhorro.Judicial or TipoBloqueoAhorro.RetencionPla)
        {
            if (string.IsNullOrEmpty(levantamientoLimpio) || levantamientoLimpio.Length > LongitudMaximaTextoOrden)
            {
                return Error.Funcional(
                    "E-AHO-LEVANTAMIENTO-REQUERIDO",
                    "El levantamiento de una medida JUDICIAL o RETENCION_PLA exige el número de la orden que lo respalda.");
            }
        }
        else if (levantamientoLimpio is not null)
        {
            return Error.Funcional(
                "E-AHO-DATOS-ORDEN-PROHIBIDOS",
                "Los bloqueos de encaje o de garante no admiten número de levantamiento judicial.");
        }

        Estado = EstadoBloqueoAhorro.Liberado;
        Hasta = fechaLiberacion;
        LevantamientoNumero = levantamientoLimpio;
        return Resultado.Exito();
    }

    /// <summary>
    /// Calcula el plazo límite UTC de ejecución de la inmovilización UAFE desde <see cref="OrdenRecibidaEnUtc"/>
    /// usando <c>PLAZO_EJECUCION_INMOVILIZACION_UAFE</c>.
    /// </summary>
    public DateTimeOffset? CalcularVencimientoEjecucionUafe(int plazoHoras)
    {
        if (Tipo != TipoBloqueoAhorro.RetencionPla || OrdenRecibidaEnUtc is not { } recibida)
        {
            return null;
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(plazoHoras);
        return recibida.ToUniversalTime().AddHours(plazoHoras);
    }

    /// <summary>
    /// Calcula el plazo límite UTC de vigencia de la inmovilización UAFE antes de requerir ratificación judicial
    /// usando <c>PLAZO_VIGENCIA_INMOVILIZACION_UAFE</c>.
    /// </summary>
    public DateTimeOffset? CalcularVencimientoVigenciaUafe(int plazoDias)
    {
        if (Tipo != TipoBloqueoAhorro.RetencionPla || OrdenRecibidaEnUtc is not { } recibida)
        {
            return null;
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(plazoDias);
        return recibida.ToUniversalTime().AddDays(plazoDias);
    }

    /// <summary>
    /// Indica si la medida <c>RETENCION_PLA</c> superó <c>PLAZO_VIGENCIA_INMOVILIZACION_UAFE</c> sin número de ratificación judicial
    /// . No levanta automáticamente la retención.
    /// </summary>
    public bool EstaVencidaSinRatificacion(DateTimeOffset ahoraUtc, int plazoDias)
    {
        if (Tipo != TipoBloqueoAhorro.RetencionPla
            || Estado != EstadoBloqueoAhorro.Vigente
            || !string.IsNullOrWhiteSpace(RatificacionNumero))
        {
            return false;
        }

        var vencimiento = CalcularVencimientoVigenciaUafe(plazoDias);
        return vencimiento.HasValue && ahoraUtc.ToUniversalTime() > vencimiento.Value;
    }

    /// <summary>
    /// Calcula la fecha límite de traslado de fondos retenidos a la cuenta única del BCE en días término
    /// usando <c>PLAZO_TRANSFERENCIA_FONDOS_RETENIDOS</c> y los feriados de <c>reg_feriado</c>.
    /// </summary>
    public static Resultado<DateOnly> CalcularVencimientoTrasladoBce(
        DateOnly fechaOrden,
        int plazoDiasTermino,
        IReadOnlyCollection<DateOnly>? feriadosVigentes = null)
    {
        if (plazoDiasTermino <= 0)
        {
            return Error.Funcional("E-REG-PARAMETRO-INVALIDO", "El plazo en días término debe ser mayor a cero.");
        }

        return CalendarioHabil.SumarDiasTermino(
            fechaOrden,
            plazoDiasTermino,
            feriadosVigentes,
            codigoErrorFecha: "E-GOB-FECHA-INVALIDA",
            codigoErrorPlazo: "E-REG-PARAMETRO-INVALIDO");
    }

    /// <summary>Reconstruye una entidad <see cref="BloqueoAhorro"/> desde almacenamiento confiable.</summary>
    public static BloqueoAhorro Reconstruir(
        Guid bloqueoId,
        Guid? cuentaAhorroId,
        TipoBloqueoAhorro tipo,
        Guid? creditoId,
        Dinero valor,
        DateOnly desde,
        DateOnly? hasta,
        EstadoBloqueoAhorro estado,
        string? ordenNumero,
        string? ordenAutoridad,
        DateTimeOffset? ordenRecibidaEnUtc,
        string? ratificacionNumero,
        string? levantamientoNumero,
        Guid? archivoId = null) =>
        new(
            bloqueoId,
            cuentaAhorroId,
            tipo,
            creditoId,
            valor,
            desde,
            hasta,
            estado,
            ordenNumero,
            ordenAutoridad,
            ordenRecibidaEnUtc?.ToUniversalTime(),
            ratificacionNumero,
            levantamientoNumero,
            archivoId);

    /// <summary>Convierte texto canónico de <c>aho_bloqueo_ahorro.tipo</c> hacia <see cref="TipoBloqueoAhorro"/>.</summary>
    public static Resultado<TipoBloqueoAhorro> ParsearTipo(string? valor) =>
        (valor?.Trim().ToUpperInvariant()) switch
        {
            "ENCAJE_CREDITO" => TipoBloqueoAhorro.EncajeCredito,
            "GARANTE" => TipoBloqueoAhorro.Garante,
            "JUDICIAL" => TipoBloqueoAhorro.Judicial,
            "RETENCION_PLA" => TipoBloqueoAhorro.RetencionPla,
            _ => Error.Funcional("E-AHO-TIPO-BLOQUEO", "El tipo de bloqueo indicado no es válido."),
        };

    /// <summary>Devuelve el literal canónico persistido en <c>aho_bloqueo_ahorro.tipo</c>.</summary>
    public static string TipoComoTexto(TipoBloqueoAhorro tipo) => tipo switch
    {
        TipoBloqueoAhorro.EncajeCredito => "ENCAJE_CREDITO",
        TipoBloqueoAhorro.Garante => "GARANTE",
        TipoBloqueoAhorro.Judicial => "JUDICIAL",
        TipoBloqueoAhorro.RetencionPla => "RETENCION_PLA",
        _ => throw new InvalidOperationException("Tipo de bloqueo de ahorro no soportado."),
    };

    /// <summary>Devuelve el literal canónico persistido en <c>aho_bloqueo_ahorro.tipo</c>.</summary>
    public string TipoComoTexto() => TipoComoTexto(Tipo);

    /// <summary>Convierte texto canónico de <c>aho_bloqueo_ahorro.estado</c> hacia <see cref="EstadoBloqueoAhorro"/>.</summary>
    public static Resultado<EstadoBloqueoAhorro> ParsearEstado(string? valor) =>
        (valor?.Trim().ToUpperInvariant()) switch
        {
            "VIGENTE" => EstadoBloqueoAhorro.Vigente,
            "LIBERADO" => EstadoBloqueoAhorro.Liberado,
            _ => Error.Funcional("E-AHO-ESTADO-BLOQUEO", "El estado del bloqueo de ahorro indicado no es válido."),
        };

    /// <summary>Devuelve el literal canónico persistido en <c>aho_bloqueo_ahorro.estado</c>.</summary>
    public static string EstadoComoTexto(EstadoBloqueoAhorro estado) => estado switch
    {
        EstadoBloqueoAhorro.Vigente => "VIGENTE",
        EstadoBloqueoAhorro.Liberado => "LIBERADO",
        _ => throw new InvalidOperationException("Estado de bloqueo de ahorro no soportado."),
    };

    /// <summary>Devuelve el literal canónico persistido en <c>aho_bloqueo_ahorro.estado</c>.</summary>
    public string EstadoComoTexto() => EstadoComoTexto(Estado);

    private static Resultado ValidarCamposOrden(
        Guid bloqueoId,
        Guid cuentaAhorroId,
        Dinero valor,
        DateOnly desde,
        string ordenNumero,
        string ordenAutoridad,
        DateTimeOffset ordenRecibidaEnUtc)
    {
        if (bloqueoId == Guid.Empty || cuentaAhorroId == Guid.Empty)
        {
            return Error.Funcional("E-AHO-BLOQUEO-ID", "El identificador del bloqueo y de la cuenta de ahorro son obligatorios.");
        }

        if (valor.Centavos < 0 || valor.Centavos > CuentaAhorro.MontoMaximoCentavos)
        {
            return Error.Funcional("E-AHO-MONTO-INVALIDO", "El monto retenido no puede ser negativo ni superar el máximo permitido.");
        }

        if (desde == default)
        {
            return Error.Funcional("E-AHO-FECHA-INVALIDA", "La fecha operativa de registro de la medida es obligatoria.");
        }

        if (string.IsNullOrWhiteSpace(ordenNumero) || ordenNumero.Trim().Length > LongitudMaximaTextoOrden)
        {
            return Error.Funcional(
                "E-AHO-ORDEN-NUMERO-REQUERIDO",
                "El número de la orden escrita es obligatorio y no debe superar 200 caracteres.");
        }

        if (string.IsNullOrWhiteSpace(ordenAutoridad) || ordenAutoridad.Trim().Length > LongitudMaximaTextoOrden)
        {
            return Error.Funcional(
                "E-AHO-ORDEN-AUTORIDAD-REQUERIDA",
                "La autoridad que emite la orden es obligatoria y no debe superar 200 caracteres.");
        }

        if (ordenRecibidaEnUtc == default)
        {
            return Error.Funcional(
                "E-AHO-ORDEN-RECEPCION-REQUERIDA",
                "La fecha y hora de recepción de la orden es obligatoria.");
        }

        return Resultado.Exito();
    }
}
