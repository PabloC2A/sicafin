using SICAFIN.Application.Common;

namespace SICAFIN.Application.Clientes.Comandos;

public sealed record CrearSucursal(
    string Nombre,
    string Codigo,
    string UsuarioId,
    string? Calle = null,
    string? NumeroCalle = null,
    string? Ciudad = null,
    string? Provincia = null,
    Guid? PadreId = null
) : IComando<Guid>;
