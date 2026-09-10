using SICAFIN.Application.Common;

namespace SICAFIN.Application.Ahorros.Comandos;

public sealed record CapitalizarInteres(Guid CuentaId, string UsuarioId) : IComando<Guid>;
