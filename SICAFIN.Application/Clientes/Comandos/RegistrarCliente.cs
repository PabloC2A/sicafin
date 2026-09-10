using SICAFIN.Application.Common;

namespace SICAFIN.Application.Clientes.Comandos;

public sealed record RegistrarCliente(
    string NumeroDocumento,
    string TipoDocumento,
    string Nombres,
    string Apellidos,
    Guid SucursalId,
    string UsuarioId,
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
