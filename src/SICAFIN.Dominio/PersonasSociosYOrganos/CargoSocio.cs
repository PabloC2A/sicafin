using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.PersonasSociosYOrganos;

/// <summary>Estados permitidos por <c>per_cargo_socio.estado</c> (<c>ES-20</c>).</summary>
public enum EstadoCargoSocio
{
    /// <summary>Cargo pendiente de pago total o parcial.</summary>
    Pendiente,

    /// <summary>Cargo totalmente recaudado.</summary>
    Pagado,

    /// <summary>Cargo condonado mediante resolución de órgano competente.</summary>
    Condonado,
}

/// <summary>
/// Cargo asignado a un socio (<c>per_cargo_socio</c>; <c>ES-20</c>, <c>SCRUM-43 / CU-D4.3 CA-5</c>, <c>DEC-101</c>).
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
        Guid? resolucionCondonacionId)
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

    /// <summary>Monto recaudado hasta el momento en centavos.</summary>
    public long Pagado { get; }

    /// <summary>Estado vigente del cargo según <c>ES-20</c>.</summary>
    public EstadoCargoSocio Estado { get; }

    /// <summary>Resolución del órgano que condonó el cargo (<c>per_cargo_socio.resolucion_condonacion_id</c>, <c>DEC-101</c>).</summary>
    public Guid? ResolucionCondonacionId { get; }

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
        Guid? resolucionCondonacionId = null)
    {
        if (cargoSocioId == Guid.Empty)
        {
            return Error.Funcional("E-GOB-CARGO-ID", "El identificador del cargo al socio es obligatorio.");
        }

        if (conceptoId == Guid.Empty)
        {
            return Error.Funcional("E-GOB-CONCEPTO-ID", "El identificador del concepto de cargo es obligatorio.");
        }

        if (valor < 0 || pagado < 0)
        {
            return Error.Funcional("E-GOB-CARGO-MONTO-INVALIDO", "Los montos del cargo al socio no pueden ser negativos.");
        }

        if (!Enum.IsDefined(estado))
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
            resolucionCondonacionId);
    }

    /// <summary>
    /// Condona un cargo pendiente conforme a <c>ES-20</c> (<c>PENDIENTE → CONDONADO</c>) y
    /// vincula <see cref="ResolucionCondonacionId"/> (<c>DEC-101</c>), rechazando cargos ya pagados,
    /// ya condonados o totalmente cubiertos.
    /// </summary>
    public Resultado<CargoSocio> Condonar(ResolucionOrgano resolucion)
    {
        if (resolucion is null || resolucion.ResolucionId == Guid.Empty)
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
            resolucion.ResolucionId);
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
}
