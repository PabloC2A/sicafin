using SICAFIN.Application.Common;

namespace SICAFIN.Application.Clientes.Comandos;

/// <summary>
/// Agrega una dirección (equiv. POST m_address + m_client_address).
/// </summary>
public sealed record AgregarDireccion(
    Guid ClienteId,
    string Tipo,
    string Ciudad,
    string Provincia,
    string UsuarioId,
    string? Calle = null,
    string? Linea1 = null,
    string? Linea2 = null,
    string? Recinto = null,
    string? Pais = null,
    string? CodigoPostal = null,
    string? Observacion = null
) : IComando<Guid>;
