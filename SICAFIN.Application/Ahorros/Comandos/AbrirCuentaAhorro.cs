using SICAFIN.Application.Common;

namespace SICAFIN.Application.Ahorros.Comandos;

public sealed record AbrirCuentaAhorro(Guid ClienteId, Guid ProductoAhorroId, string UsuarioId) : IComando<Guid>;
