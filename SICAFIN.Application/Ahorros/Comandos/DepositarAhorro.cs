using SICAFIN.Application.Common;

namespace SICAFIN.Application.Ahorros.Comandos;

public sealed record DepositarAhorro(
    Guid CuentaId,
    decimal Monto,
    Guid MedioPagoId,
    string UsuarioId,
    Guid? TurnoId = null,
    string? Referencia = null,
    string? Banco = null) : IComando<Guid>;
