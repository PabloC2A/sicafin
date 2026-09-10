using SICAFIN.Application.Common;

namespace SICAFIN.Application.Clientes.Comandos;

/// <summary>
/// Agrega un identificador adicional al cliente (equiv. POST m_client_identifier).
/// </summary>
public sealed record AgregarIdentificador(
    Guid ClienteId,
    string TipoDocumento,
    string Numero,
    string UsuarioId,
    string? Descripcion = null,
    DateOnly? FechaEmision = null,
    DateOnly? FechaVencimiento = null
) : IComando<Guid>;
