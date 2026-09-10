using SICAFIN.Application.Common;

namespace SICAFIN.Application.Creditos.Comandos;

public sealed record DesembolsarCredito(
    Guid CreditoId,
    Guid MedioPagoId,
    string UsuarioId,
    Guid? TurnoId = null) : IComando<Guid>;
