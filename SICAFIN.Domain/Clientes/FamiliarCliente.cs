using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Clientes;

/// <summary>
/// Traducción de m_family_members (ClientFamilyMembers.java).
/// En SICAFIN sirve también como referencia personal / garante.
/// CodeValues de Fineract (relationship, marital, gender, profession) se
/// simplifican a enum + strings.
/// </summary>
public sealed class FamiliarCliente : EntidadBase
{
    public Guid ClienteId { get; private set; }
    public string Nombres { get; private set; } = null!;
    public string? Apellidos { get; private set; }
    public Parentesco Parentesco { get; private set; }
    public string? Telefono { get; private set; }
    public DateOnly? FechaNacimiento { get; private set; }
    public Genero? Genero { get; private set; }
    public bool EsDependiente { get; private set; }
    public string? Ocupacion { get; private set; }
    public string? Observacion { get; private set; }

    private FamiliarCliente() { }

    internal FamiliarCliente(
        Guid clienteId,
        string nombres,
        Parentesco parentesco,
        string? apellidos = null,
        string? telefono = null,
        DateOnly? fechaNacimiento = null,
        Genero? genero = null,
        bool esDependiente = false,
        string? ocupacion = null,
        string? observacion = null)
    {
        if (clienteId == Guid.Empty)
            throw new DomainException("El cliente es obligatorio.");
        if (string.IsNullOrWhiteSpace(nombres))
            throw new DomainException("Los nombres del familiar/referencia son obligatorios.");

        ClienteId = clienteId;
        Nombres = nombres.Trim();
        Apellidos = string.IsNullOrWhiteSpace(apellidos) ? null : apellidos.Trim();
        Parentesco = parentesco;
        Telefono = string.IsNullOrWhiteSpace(telefono) ? null : telefono.Trim();
        FechaNacimiento = fechaNacimiento;
        Genero = genero;
        EsDependiente = esDependiente;
        Ocupacion = string.IsNullOrWhiteSpace(ocupacion) ? null : ocupacion.Trim();
        Observacion = string.IsNullOrWhiteSpace(observacion) ? null : observacion.Trim();
    }

    internal void Actualizar(string nombres, Parentesco parentesco, string? apellidos, string? telefono,
        DateOnly? fechaNacimiento, Genero? genero, bool esDependiente, string? ocupacion)
    {
        var datos = new FamiliarCliente(ClienteId, nombres, parentesco, apellidos, telefono,
            fechaNacimiento, genero, esDependiente, ocupacion, Observacion);
        Nombres = datos.Nombres; Apellidos = datos.Apellidos; Parentesco = datos.Parentesco;
        Telefono = datos.Telefono; FechaNacimiento = datos.FechaNacimiento; Genero = datos.Genero;
        EsDependiente = datos.EsDependiente; Ocupacion = datos.Ocupacion;
        ModificadoEn = DateTime.UtcNow;
    }

    public string NombreCompleto =>
        string.IsNullOrWhiteSpace(Apellidos) ? Nombres : $"{Nombres} {Apellidos}";

    public int? Edad
    {
        get
        {
            if (!FechaNacimiento.HasValue) return null;
            var hoy = DateOnly.FromDateTime(DateTime.UtcNow);
            var edad = hoy.Year - FechaNacimiento.Value.Year;
            if (FechaNacimiento.Value > hoy.AddYears(-edad)) edad--;
            return edad;
        }
    }
}
