using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.Identidad;

/// <summary>Medio de contacto registrado para una persona (<c>per_persona_contacto</c>).</summary>
public sealed class ContactoPersona
{
    private ContactoPersona(
        Guid contactoId,
        Guid personaId,
        string tipo,
        string valor,
        bool principal)
    {
        ContactoId = contactoId;
        PersonaId = personaId;
        Tipo = tipo;
        Valor = valor;
        Principal = principal;
    }

    /// <summary>Identificador único del medio de contacto.</summary>
    public Guid ContactoId { get; }

    /// <summary>Persona titular del contacto.</summary>
    public Guid PersonaId { get; }

    /// <summary>Tipo de contacto (<c>CELULAR</c>, <c>FIJO</c> o <c>EMAIL</c>).</summary>
    public string Tipo { get; }

    /// <summary>Dato de contacto (número o correo electrónico).</summary>
    public string Valor { get; }

    /// <summary>Indica si constituye el contacto principal de la persona.</summary>
    public bool Principal { get; }

    /// <summary>Crea un contacto validando tipo permitido y longitud del valor.</summary>
    public static Resultado<ContactoPersona> Crear(
        Guid contactoId,
        Guid personaId,
        string tipo,
        string valor,
        bool principal)
    {
        if (contactoId == Guid.Empty || personaId == Guid.Empty)
        {
            return Error.Funcional("E-PER-CONTACTO-ID", "El identificador de contacto y persona es obligatorio.");
        }

        var tipoNorm = tipo?.Trim().ToUpperInvariant() ?? string.Empty;
        if (tipoNorm is not ("CELULAR" or "FIJO" or "EMAIL"))
        {
            return Error.Funcional("E-PER-TIPO-CONTACTO", "El tipo de contacto debe ser CELULAR, FIJO o EMAIL.");
        }

        var valorNorm = valor?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(valorNorm) || valorNorm.Length > 200)
        {
            return Error.Funcional("E-PER-CONTACTO-VALOR", "El valor de contacto es obligatorio y no puede superar 200 caracteres.");
        }

        if (tipoNorm == "EMAIL" && !CorreoElectronico.EsValido(valorNorm))
        {
            return Error.Funcional("E-PER-EMAIL-INVALIDO", "El correo electrónico del contacto no tiene un formato válido.");
        }

        return new ContactoPersona(contactoId, personaId, tipoNorm, valorNorm, principal);
    }

    /// <summary>Reconstruye un contacto persistido desde base de datos.</summary>
    public static ContactoPersona Reconstruir(
        Guid contactoId,
        Guid personaId,
        string tipo,
        string valor,
        bool principal) =>
        new(contactoId, personaId, tipo, valor, principal);
}
