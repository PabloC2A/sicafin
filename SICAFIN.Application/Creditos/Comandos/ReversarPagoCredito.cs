using SICAFIN.Application.Common;

namespace SICAFIN.Application.Creditos.Comandos;

/// <summary>
/// Devuelve el dinero del último pago por ventanilla y lo revierte
/// (cuotas + asiento espejo). El desembolso nunca se revierte.
/// </summary>
public sealed record ReversarPagoCredito(Guid CreditoId, string Motivo, string UsuarioId, Guid TurnoId)
    : IComando<Guid>;
