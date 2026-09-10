using SICAFIN.Application.Common;

namespace SICAFIN.Application.Clientes.Comandos;

public sealed record SubordinarSucursal(Guid SucursalId, Guid? PadreId, string UsuarioId) : IComando<Guid>;
