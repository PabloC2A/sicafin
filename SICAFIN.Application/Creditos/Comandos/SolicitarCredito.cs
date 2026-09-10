using SICAFIN.Application.Common;

namespace SICAFIN.Application.Creditos.Comandos;

public sealed record SolicitarCredito(
    Guid ClienteId,
    Guid ProductoCreditoId,
    decimal Monto,
    int PlazoMeses,
    string UsuarioId) : IComando<Guid>;
