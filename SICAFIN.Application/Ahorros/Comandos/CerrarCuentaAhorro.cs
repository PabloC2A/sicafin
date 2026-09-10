using SICAFIN.Application.Common;

namespace SICAFIN.Application.Ahorros.Comandos;

public sealed record CerrarCuentaAhorro(Guid CuentaId, string UsuarioId) : IComando<Guid>;
