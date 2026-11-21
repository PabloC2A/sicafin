using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Creditos.Comandos;

/// <summary>
/// Devuelve el dinero del último pago por ventanilla y lo revierte
/// (cuotas + asiento espejo). El desembolso nunca se revierte.
/// </summary>
[RequierePermiso(Permisos.CreditosAprobar)]
public sealed record ReversarPagoCredito(Guid CreditoId, string Motivo, string UsuarioId, Guid TurnoId)
    : IComando<Guid>
{
    public int? SecuenciaPagoRevisado { get; init; }
}
