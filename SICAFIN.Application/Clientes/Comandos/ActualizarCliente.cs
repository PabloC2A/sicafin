using SICAFIN.Application.Common;

namespace SICAFIN.Application.Clientes.Comandos;

public sealed record ActualizarCliente(
    Guid ClienteId,
    string UsuarioId,
    string Nombres,
    string Apellidos,
    string? Calle = null,
    string? NumeroCalle = null,
    string? Ciudad = null,
    string? Provincia = null,
    DateOnly? FechaNacimiento = null,
    string? Genero = null,
    string? Telefono = null,
    string? Email = null,
    string? Celular = null,
    string? Observaciones = null
) : IComando<Guid>;
