using SICAFIN.Dominio.Comun;


namespace SICAFIN.Dominio.Identidad;

/// <summary>Estados permitidos de un proveedor (<c>per_proveedor.estado</c>; <c> Proveedor</c>).</summary>
public enum EstadoProveedor
{
    /// <summary>Proveedor habilitado para operar con la institución.</summary>
    Activo,

    /// <summary>Proveedor inactivo cuya relación contractual fue terminada o suspendida.</summary>
    Inactivo,
}

/// <summary>
/// Raíz de agregado <c>Proveedor</c> (<c>per_proveedor</c>).
/// Puede asociarse a una persona natural o jurídica previamente registrada.
/// </summary>
public sealed class Proveedor
{
    /// <summary>Longitud máxima de <c>per_proveedor.bien_o_servicio</c>.</summary>
    public const int LongitudMaximaBienOServicio = 2000;

    private Proveedor(
        Guid proveedorId,
        Guid personaId,
        string bienOServicio,
        bool esFondeador,
        EstadoProveedor estado)
    {
        ProveedorId = proveedorId;
        PersonaId = personaId;
        BienOServicio = bienOServicio;
        EsFondeador = esFondeador;
        Estado = estado;
    }

    /// <summary>Identificador único del proveedor (<c>per_proveedor.proveedor_id</c>).</summary>
    public Guid ProveedorId { get; }

    /// <summary>Identificador de la persona natural o jurídica proveedora (<c>per_proveedor.persona_id</c>).</summary>
    public Guid PersonaId { get; }

    /// <summary>Descripción del bien o servicio que provee (<c>per_proveedor.bien_o_servicio</c>).</summary>
    public string BienOServicio { get; }

    /// <summary>Indica si el proveedor actúa como fondeador de la institución (<c>per_proveedor.es_fondeador</c>).</summary>
    public bool EsFondeador { get; }

    /// <summary>Estado vigente del proveedor (<c>per_proveedor.estado</c>).</summary>
    public EstadoProveedor Estado { get; private set; }

    /// <summary>Registra una persona natural o jurídica como proveedor en estado <c>ACTIVO</c>.</summary>
    public static Resultado<Proveedor> Registrar(
        Guid proveedorId,
        Persona persona,
        string bienOServicio,
        bool esFondeador)
    {
        if (proveedorId == Guid.Empty)
        {
            return Error.Funcional(
                "E-PER-PROVEEDOR-ID",
                "El identificador del proveedor es obligatorio.");
        }

        if (persona is null)
        {
            return Error.Funcional(
                "E-PER-NO-ENCONTRADA",
                "La persona indicada no existe en el registro institucional.");
        }

        if (persona.TipoPersona is not ("N" or "J"))
        {
            return Error.Funcional(
                "E-PER-PROVEEDOR-PERSONA",
                "El proveedor debe corresponder a una persona natural o jurídica válida.");
        }

        var descripcionLimpia = bienOServicio?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(descripcionLimpia) || descripcionLimpia.Length > LongitudMaximaBienOServicio)
        {
            return Error.Funcional(
                "E-PER-PROVEEDOR-BIEN-SERVICIO",
                "La descripción del bien o servicio es obligatoria y no debe superar 2000 caracteres.");
        }

        return new Proveedor(
            proveedorId,
            persona.PersonaId,
            descripcionLimpia,
            esFondeador,
            EstadoProveedor.Activo);
    }

    /// <summary>
    /// Cambia el estado del proveedor (<c>Proveedor.cambiarEstado</c>;
    /// Flujo 1a).
    /// </summary>
    public Resultado CambiarEstado(EstadoProveedor nuevoEstado)
    {
        if (!Enum.IsDefined(nuevoEstado))
        {
            return Error.Funcional("E-PER-ESTADO-PROVEEDOR", "El estado de proveedor no es válido.");
        }

        if (Estado == nuevoEstado)
        {
            return Error.Funcional(
                "E-PER-PROVEEDOR-ESTADO-SIN-CAMBIO",
                "El proveedor ya se encuentra en el estado solicitado.");
        }

        Estado = nuevoEstado;
        return Resultado.Exito();
    }

    /// <summary>Reconstruye un agregado <see cref="Proveedor"/> desde almacenamiento confiable.</summary>
    public static Proveedor Reconstruir(
        Guid proveedorId,
        Guid personaId,
        string bienOServicio,
        bool esFondeador,
        EstadoProveedor estado) =>
        new(proveedorId, personaId, bienOServicio, esFondeador, estado);

    /// <summary>Convierte texto canónico hacia <see cref="EstadoProveedor"/>.</summary>
    public static Resultado<EstadoProveedor> ParsearEstado(string? valor) =>
        (valor?.Trim().ToUpperInvariant()) switch
        {
            "ACTIVO" => EstadoProveedor.Activo,
            "INACTIVO" => EstadoProveedor.Inactivo,
            _ => Error.Funcional(
                "E-PER-PROVEEDOR-ESTADO",
                "El estado del proveedor debe ser ACTIVO o INACTIVO."),
        };

    /// <summary>Devuelve el literal canónico persistido en <c>per_proveedor.estado</c>.</summary>
    public static string EstadoComoTexto(EstadoProveedor estado) => estado switch
    {
        EstadoProveedor.Activo => "ACTIVO",
        EstadoProveedor.Inactivo => "INACTIVO",
        _ => throw new InvalidOperationException("Estado de proveedor no soportado."),
    };

    /// <summary>Devuelve el literal canónico persistido en <c>per_proveedor.estado</c>.</summary>
    public string EstadoComoTexto() => EstadoComoTexto(Estado);
}
