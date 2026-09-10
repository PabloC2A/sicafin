using SICAFIN.Application.Common;

namespace SICAFIN.Application.Creditos.Comandos;

public sealed record RegistrarPausaMora(Guid CreditoId, DateOnly Desde, DateOnly Hasta, string Motivo, string UsuarioId) : IComando<Guid>;
