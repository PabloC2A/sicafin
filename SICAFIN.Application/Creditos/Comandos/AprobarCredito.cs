using SICAFIN.Application.Common;

namespace SICAFIN.Application.Creditos.Comandos;

public sealed record AprobarCredito(Guid CreditoId, string UsuarioId) : IComando<Guid>;
