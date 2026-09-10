using SICAFIN.Application.Common;

namespace SICAFIN.Application.Creditos.Comandos;

public sealed record ExonerarCargoCredito(Guid CreditoId, int Indice, string UsuarioId, string? Motivo = null) : IComando<Guid>;
