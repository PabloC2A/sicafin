using SICAFIN.Dominio.Comun;


namespace SICAFIN.Dominio.Socios;

/// <summary>Estados permitidos por <c>per_cargo_socio.estado</c>.</summary>
public enum EstadoCargoSocio
{
    /// <summary>Cargo pendiente de pago total o parcial.</summary>
    Pendiente,

    /// <summary>Cargo totalmente recaudado.</summary>
    Pagado,

    /// <summary>Cargo condonado mediante resolución de órgano competente.</summary>
    Condonado,
}

/// <summary>Causales estatutarias válidas para imponer una multa a un socio.</summary>
public enum CausalMultaSocio
{
    /// <summary>Inasistencia injustificada a sesión convocada del órgano.</summary>
    Inasistencia,

    /// <summary>Otra falta tipificada en el estatuto de la caja.</summary>
    OtraFaltaEstatuto,
}

/// <summary>
/// Cargo asignado a un socio (<c>per_cargo_socio</c>).
/// </summary>
public sealed class CargoSocio
{
    private CargoSocio(
        Guid cargoSocioId,
        Guid? socioId,
        Guid conceptoId,
        Guid? sesionId,
        DateOnly fecha,
        long valor,
        long pagado,
        EstadoCargoSocio estado,
        Guid? resolucionCondonacionId,
        CausalMultaSocio? causal)
    {
        CargoSocioId = cargoSocioId;
        SocioId = socioId;
        ConceptoId = conceptoId;
        SesionId = sesionId;
        Fecha = fecha;
        Valor = valor;
        Pagado = pagado;
        Estado = estado;
        ResolucionCondonacionId = resolucionCondonacionId;
        Causal = causal;
    }

    /// <summary>Identificador único del cargo (<c>per_cargo_socio.cargo_socio_id</c>).</summary>
    public Guid CargoSocioId { get; }

    /// <summary>Identificador del socio deudor cuando aplica.</summary>
    public Guid? SocioId { get; }

    /// <summary>Concepto que originó el cargo.</summary>
    public Guid ConceptoId { get; }

    /// <summary>Sesión en la que se originó el cargo cuando aplica.</summary>
    public Guid? SesionId { get; }

    /// <summary>Fecha operativa de generación del cargo.</summary>
    public DateOnly Fecha { get; }

    /// <summary>Valor total del cargo en centavos.</summary>
    public long Valor { get; }

    public CausalMultaSocio? Causal { get; }

    public Dinero ValorTotal => Dinero.DeCentavos(Valor);

    public Dinero ValorPagado => Dinero.DeCentavos(Pagado);

    /// <summary>Monto recaudado hasta el momento en centavos.</summary>
    public long Pagado { get; }

    /// <summary>Estado vigente del cargo del socio.</summary>
    public EstadoCargoSocio Estado { get; }

    /// <summary>Resolución del órgano que condonó el cargo (<c>per_cargo_socio.resolucion_condonacion_id</c>).</summary>
    public Guid? ResolucionCondonacionId { get; }

    /// <summary>Saldo pendiente por recaudar en centavos (<c>Valor - Pagado</c>).</summary>
    public Dinero SaldoPendiente => ValorTotal - ValorPagado;

    /// <summary>Crea un cargo pendiente por multa estatutaria asignado a un socio.</summary>
    public static Resultado<CargoSocio> CrearParaMulta(
        Guid cargoSocioId,
        Guid socioId,
        Guid conceptoId,
        Guid sesionId,
        DateOnly fecha,
        Dinero valor,
        CausalMultaSocio causal = CausalMultaSocio.Inasistencia)
    {
        if (!Enum.IsDefined(causal))
        {
            return Error.Funcional("E-GOB-CAUSAL-MULTA", "La causal de multa no es válida.");
        }

        if (cargoSocioId == Guid.Empty)
        {
            return Error.Funcional("E-GOB-CARGO-ID", "El identificador del cargo al socio es obligatorio.");
        }

        if (socioId == Guid.Empty)
        {
            return Error.Funcional("E-GOB-SOCIO-REQUERIDO", "El identificador del socio es obligatorio.");
        }

        if (conceptoId == Guid.Empty)
        {
            return Error.Funcional("E-GOB-CONCEPTO-ID", "El identificador del concepto de cargo es obligatorio.");
        }

        if (sesionId == Guid.Empty)
        {
            return Error.Funcional("E-GOB-SESION-ID", "El identificador de la sesión es obligatorio.");
        }

        if (fecha == default)
        {
            return Error.Funcional("E-OP-FECHA-NO-ABIERTA", "La fecha operativa del cargo es obligatoria.");
        }

        if (valor.Centavos <= 0 || valor.Centavos > ConceptoCargo.ValorMaximoCentavos)
        {
            return Error.Funcional(
                "E-GOB-CARGO-MONTO-INVALIDO",
                "El valor de la multa debe ser mayor a cero centavos y estar dentro del rango permitido.");
        }

        return new CargoSocio(
            cargoSocioId,
            socioId,
            conceptoId,
            sesionId,
            fecha,
            valor.Centavos,
            pagado: 0L,
            EstadoCargoSocio.Pendiente,
            resolucionCondonacionId: null,
            causal);
    }

    /// <summary>Reconstruye un cargo existente validando invariantes básicas de estado.</summary>
    public static Resultado<CargoSocio> Reconstruir(
        Guid cargoSocioId,
        Guid? socioId,
        Guid conceptoId,
        Guid? sesionId,
        DateOnly fecha,
        long valor,
        long pagado,
        EstadoCargoSocio estado,
        Guid? resolucionCondonacionId = null,
        CausalMultaSocio? causal = null)
    {
        if (cargoSocioId == Guid.Empty)
        {
            return Error.Funcional("E-GOB-CARGO-ID", "El identificador del cargo al socio es obligatorio.");
        }

        if (conceptoId == Guid.Empty)
        {
            return Error.Funcional("E-GOB-CONCEPTO-ID", "El identificador del concepto de cargo es obligatorio.");
        }

        if (socioId == Guid.Empty || sesionId == Guid.Empty || fecha == default)
        {
            return Error.Funcional("E-GOB-CARGO-ID", "La fecha y las referencias del cargo deben ser válidas.");
        }

        if (causal.HasValue && !Enum.IsDefined(causal.Value))
        {
            return Error.Funcional("E-GOB-CAUSAL-MULTA", "La causal de multa no es válida.");
        }

        if (valor is < 0 or > Dinero.MaximoCentavos || pagado < 0 || pagado > valor)
        {
            return Error.Funcional("E-GOB-CARGO-MONTO-INVALIDO", "El monto pagado debe estar entre cero y el valor total del cargo dentro del rango permitido.");
        }

        if (!Enum.IsDefined(estado) || (estado == EstadoCargoSocio.Pagado && pagado != valor))
        {
            return Error.Funcional("E-GOB-CARGO-ESTADO-INVALIDO", "El estado del cargo al socio no es válido.");
        }

        var tieneResolucionValida = resolucionCondonacionId.HasValue && resolucionCondonacionId.Value != Guid.Empty;
        if (resolucionCondonacionId.HasValue && resolucionCondonacionId.Value == Guid.Empty)
        {
            return Error.Funcional("E-GOB-RESOLUCION-REQUERIDA", "El identificador de la resolución de condonación no es válido.");
        }

        if ((estado == EstadoCargoSocio.Condonado) != tieneResolucionValida)
        {
            return Error.Funcional(
                "E-GOB-RESOLUCION-REQUERIDA",
                "La resolución de condonación es obligatoria únicamente cuando el cargo está condonado.");
        }

        return new CargoSocio(
            cargoSocioId,
            socioId,
            conceptoId,
            sesionId,
            fecha,
            valor,
            pagado,
            estado,
            resolucionCondonacionId,
            causal);
    }

    /// <summary>
    /// Condona un cargo pendiente conforme a (<c>PENDIENTE → CONDONADO</c>) y
    /// vincula <see cref="ResolucionCondonacionId"/>, rechazando cargos ya pagados,
    /// ya condonados o totalmente cubiertos.
    /// </summary>
    public Resultado<CargoSocio> Condonar(Guid resolucionId)
    {
        if (resolucionId == Guid.Empty)
        {
            return Error.Funcional(
                "E-GOB-RESOLUCION-REQUERIDA",
                "Toda condonación de cargo debe estar respaldada por una resolución válida.");
        }

        if (Estado == EstadoCargoSocio.Pagado)
        {
            return Error.Funcional(
                "E-GOB-CARGO-YA-PAGADO",
                "No se puede condonar un cargo al socio que ya se encuentra pagado.");
        }

        if (Estado == EstadoCargoSocio.Condonado)
        {
            return Error.Funcional(
                "E-GOB-CARGO-YA-CONDONADO",
                "El cargo al socio indicado ya fue condonado previamente.");
        }

        if (Valor > 0 && Pagado >= Valor)
        {
            return Error.Funcional(
                "E-GOB-CARGO-SALDADO",
                "El cargo al socio ya cubrió la totalidad de su valor y no admite condonación.");
        }

        return new CargoSocio(
            CargoSocioId,
            SocioId,
            ConceptoId,
            SesionId,
            Fecha,
            Valor,
            Pagado,
            EstadoCargoSocio.Condonado,
            resolucionId,
            Causal);
    }

    /// <summary>
    /// Aplica un cobro total o parcial en centavos al cargo del socio conforme a
    /// : cuando el valor recaudado acumulado cubre <see cref="Valor"/>, el cargo
    /// transiciona a <see cref="EstadoCargoSocio.Pagado"/>; si es parcial, permanece
    /// <see cref="EstadoCargoSocio.Pendiente"/> por la diferencia (<see cref="SaldoPendiente"/>).
    /// </summary>
    public Resultado<CargoSocio> Cobrar(Dinero monto)
    {
        if (Estado == EstadoCargoSocio.Condonado)
        {
            return Error.Funcional(
                "E-GOB-CARGO-YA-CONDONADO",
                "El cargo al socio fue condonado y no admite cobros.");
        }

        if (Estado == EstadoCargoSocio.Pagado)
        {
            return Error.Funcional(
                "E-GOB-CARGO-YA-PAGADO",
                "El cargo al socio ya se encuentra pagado en su totalidad.");
        }

        if (monto.Centavos <= 0)
        {
            return Error.Funcional(
                "E-GOB-CARGO-MONTO-INVALIDO",
                "El monto a cobrar del cargo debe ser mayor que cero centavos.");
        }

        if (SaldoPendiente.Centavos <= 0)
        {
            return Error.Funcional(
                "E-GOB-CARGO-SALDADO",
                "El cargo al socio no tiene saldo pendiente por cobrar.");
        }

        if (monto.Centavos > SaldoPendiente.Centavos)
        {
            return Error.Funcional(
                "E-GOB-CARGO-PAGO-EXCEDE-SALDO",
                "El monto a cobrar supera el saldo pendiente del cargo.");
        }

        long nuevoPagado;
        try
        {
            nuevoPagado = checked(Pagado + monto.Centavos);
        }
        catch (OverflowException)
        {
            return Error.Funcional(
                "E-GOB-CARGO-MONTO-INVALIDO",
                "El monto acumulado pagado del cargo supera el máximo permitido.");
        }

        var nuevoEstado = nuevoPagado >= Valor
            ? EstadoCargoSocio.Pagado
            : EstadoCargoSocio.Pendiente;

        return new CargoSocio(
            CargoSocioId,
            SocioId,
            ConceptoId,
            SesionId,
            Fecha,
            Valor,
            nuevoPagado,
            nuevoEstado,
            ResolucionCondonacionId,
            Causal);
    }

    /// <summary>Convierte un literal persistido hacia <see cref="EstadoCargoSocio"/>.</summary>
    public static Resultado<EstadoCargoSocio> ParsearEstado(string? valor) =>
        (valor?.Trim().ToUpperInvariant()) switch
        {
            "PENDIENTE" => EstadoCargoSocio.Pendiente,
            "PAGADO" => EstadoCargoSocio.Pagado,
            "CONDONADO" => EstadoCargoSocio.Condonado,
            _ => Error.Funcional("E-GOB-CARGO-ESTADO-INVALIDO", "El estado del cargo al socio no es válido."),
        };

    /// <summary>Devuelve el literal canónico persistido en <c>per_cargo_socio.estado</c>.</summary>
    public string EstadoComoTexto() => Estado switch
    {
        EstadoCargoSocio.Pendiente => "PENDIENTE",
        EstadoCargoSocio.Pagado => "PAGADO",
        EstadoCargoSocio.Condonado => "CONDONADO",
        _ => throw new InvalidOperationException("Estado de cargo al socio no soportado."),
    };

    /// <summary>Convierte un literal textual hacia <see cref="CausalMultaSocio"/>.</summary>
    public static Resultado<CausalMultaSocio> ParsearCausalMulta(string? valor) =>
        (valor?.Trim().ToUpperInvariant()) switch
        {
            "INASISTENCIA" => CausalMultaSocio.Inasistencia,
            "OTRA_FALTA_ESTATUTO" => CausalMultaSocio.OtraFaltaEstatuto,
            _ => Error.Funcional(
                "E-GOB-CAUSAL-MULTA",
                "La causal de la multa debe ser INASISTENCIA u OTRA_FALTA_ESTATUTO."),
        };

    /// <summary>Devuelve el literal canónico de una causal de multa estatutaria.</summary>
    public static string CausalComoTexto(CausalMultaSocio causal) => causal switch
    {
        CausalMultaSocio.Inasistencia => "INASISTENCIA",
        CausalMultaSocio.OtraFaltaEstatuto => "OTRA_FALTA_ESTATUTO",
        _ => throw new InvalidOperationException("Causal de multa no soportada."),
    };
}
