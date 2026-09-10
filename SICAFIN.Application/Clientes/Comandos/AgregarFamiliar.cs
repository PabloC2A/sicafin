using SICAFIN.Application.Common;

namespace SICAFIN.Application.Clientes.Comandos;

/// <summary>
/// Agrega un familiar / referencia (equiv. POST m_family_members).
/// </summary>
public sealed record AgregarFamiliar(
    Guid ClienteId,
    string Nombres,
    string Parentesco,
    string UsuarioId,
    string? Apellidos = null,
    string? Telefono = null,
    DateOnly? FechaNacimiento = null,
    string? Genero = null,
    bool EsDependiente = false,
    string? Ocupacion = null,
    string? Observacion = null
) : IComando<Guid>;
