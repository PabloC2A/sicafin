using SICAFIN.Application.Common;

namespace SICAFIN.Application.Clientes.Comandos;

public sealed record AnularCargo(Guid CargoClienteId, string Motivo, string UsuarioId) : IComando<Guid>;
