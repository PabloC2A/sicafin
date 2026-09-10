using SICAFIN.Application.Common;

namespace SICAFIN.Application.Creditos.Comandos;

public sealed record PagarCuota(
    Guid CreditoId,
    decimal Monto,
    Guid MedioPagoId,
    string UsuarioId,
    Guid? TurnoId = null,
    string? Referencia = null,
    string? Banco = null,
    bool PermitirExcedente = false) : IComando<Guid>;
