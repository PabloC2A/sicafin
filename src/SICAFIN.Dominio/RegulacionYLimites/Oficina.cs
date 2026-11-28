using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.RegulacionYLimites;

/// <summary>
/// Única oficina operativa autorizada de la caja (<c>reg_oficina</c>; Art. 316 JPRF num. 4,
/// SCRUM-34 / CU-D13.3).
/// </summary>
public sealed class Oficina
{
    private Oficina(
        Guid oficinaId,
        Guid institucionId,
        string parroquiaId,
        string codigoSeps,
        string direccion,
        string? referencia,
        bool exhibeAutorizacion)
    {
        OficinaId = oficinaId;
        InstitucionId = institucionId;
        ParroquiaId = parroquiaId;
        CodigoSeps = codigoSeps;
        Direccion = direccion;
        Referencia = referencia;
        ExhibeAutorizacion = exhibeAutorizacion;
    }

    /// <summary>Identificador único de la oficina (<c>reg_oficina.oficina_id</c>).</summary>
    public Guid OficinaId { get; }

    /// <summary>Identificador de la institución única propietaria.</summary>
    public Guid InstitucionId { get; }

    /// <summary>Identificador de la parroquia registrada en <c>reg_parroquia</c>.</summary>
    public string ParroquiaId { get; private set; }

    /// <summary>Código asignado por la SEPS al punto de atención.</summary>
    public string CodigoSeps { get; }

    /// <summary>Dirección física de la oficina.</summary>
    public string Direccion { get; private set; }

    /// <summary>Referencia adicional de ubicación.</summary>
    public string? Referencia { get; private set; }

    /// <summary>Indica si la autorización de funcionamiento se exhibe en lugar visible.</summary>
    public bool ExhibeAutorizacion { get; private set; }

    /// <summary>Crea la única oficina de la institución validando códigos y dirección (CA-1, CA-6).</summary>
    public static Resultado<Oficina> Crear(
        Guid oficinaId,
        Guid institucionId,
        string parroquiaId,
        string codigoSeps,
        string direccion,
        string? referencia,
        bool exhibeAutorizacion)
    {
        if (oficinaId == Guid.Empty)
        {
            return Error.Funcional("E-REG-OFICINA-ID", "El identificador de la oficina es obligatorio.");
        }

        if (institucionId == Guid.Empty)
        {
            return Error.Funcional("E-REG-INSTITUCION-ID", "La oficina debe vincularse a una institución válida.");
        }

        var parroquiaLimpia = parroquiaId?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(parroquiaLimpia) || parroquiaLimpia.Length > 30)
        {
            return Error.Funcional(
                "E-REG-PARROQUIA",
                "La parroquia de la oficina es obligatoria y no debe superar los 30 caracteres.");
        }

        var codigoLimpio = codigoSeps?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(codigoLimpio) || codigoLimpio.Length > 200)
        {
            return Error.Funcional(
                "E-REG-CODIGO-SEPS-OFICINA",
                "El código SEPS de la oficina es obligatorio y no debe superar los 200 caracteres.");
        }

        var validacionDireccion = ValidarDireccionYReferencia(direccion, referencia);
        if (validacionDireccion.EsFallo)
        {
            return validacionDireccion.Error;
        }

        return new Oficina(
            oficinaId,
            institucionId,
            parroquiaLimpia,
            codigoLimpio,
            validacionDireccion.Valor.Direccion,
            validacionDireccion.Valor.Referencia,
            exhibeAutorizacion);
    }

    /// <summary>Reconstruye una oficina desde almacenamiento confiable.</summary>
    public static Oficina Reconstruir(
        Guid oficinaId,
        Guid institucionId,
        string parroquiaId,
        string codigoSeps,
        string direccion,
        string? referencia,
        bool exhibeAutorizacion) =>
        new(
            oficinaId,
            institucionId,
            parroquiaId,
            codigoSeps,
            direccion,
            referencia,
            exhibeAutorizacion);

    /// <summary>
    /// Actualiza dirección, referencia y opcionalmente parroquia o exhibición de autorización
    /// (<c>Oficina.actualizarDireccion</c>; Flujo 1a CA-2).
    /// </summary>
    public Resultado ActualizarDireccion(
        string nuevaDireccion,
        string? nuevaReferencia,
        string? nuevaParroquiaId = null,
        bool? exhibeAutorizacion = null)
    {
        var validacionDireccion = ValidarDireccionYReferencia(nuevaDireccion, nuevaReferencia);
        if (validacionDireccion.EsFallo)
        {
            return validacionDireccion.Error;
        }

        if (nuevaParroquiaId is not null)
        {
            var parroquiaLimpia = nuevaParroquiaId.Trim();
            if (string.IsNullOrEmpty(parroquiaLimpia) || parroquiaLimpia.Length > 30)
            {
                return Error.Funcional(
                    "E-REG-PARROQUIA",
                    "La parroquia de la oficina es obligatoria y no debe superar los 30 caracteres.");
            }

            ParroquiaId = parroquiaLimpia;
        }

        Direccion = validacionDireccion.Valor.Direccion;
        Referencia = validacionDireccion.Valor.Referencia;
        if (exhibeAutorizacion is { } exhibe)
        {
            ExhibeAutorizacion = exhibe;
        }

        return Resultado.Exito();
    }

    private static Resultado<(string Direccion, string? Referencia)> ValidarDireccionYReferencia(
        string? direccion,
        string? referencia)
    {
        var direccionLimpia = direccion?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(direccionLimpia) || direccionLimpia.Length > 2000)
        {
            return Error.Funcional(
                "E-REG-DIRECCION-OFICINA",
                "La dirección de la oficina es obligatoria y no debe superar los 2000 caracteres.");
        }

        var referenciaLimpia = referencia?.Trim();
        if (string.IsNullOrEmpty(referenciaLimpia))
        {
            referenciaLimpia = null;
        }
        else if (referenciaLimpia.Length > 200)
        {
            return Error.Funcional(
                "E-REG-REFERENCIA-OFICINA",
                "La referencia de la oficina no debe superar los 200 caracteres.");
        }

        return (direccionLimpia, referenciaLimpia);
    }
}
