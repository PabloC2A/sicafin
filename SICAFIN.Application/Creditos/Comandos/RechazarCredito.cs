using SICAFIN.Application.Common;

namespace SICAFIN.Application.Creditos.Comandos;

public sealed record RechazarCredito(Guid CreditoId, string Motivo, string UsuarioId) : IComando<Guid>;
