using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Creditos.Comandos;

/// <summary>
/// Devuelve en efectivo el saldo a favor del socio (equiv. CREDIT_BALANCE_REFUND):
/// descuenta el favor, mueve el turno y contabiliza el espejo del valor a favor del socio.
/// </summary>
[RequierePermiso(Permisos.CreditosAprobar)]
public sealed record ReembolsarFavor(
    Guid CreditoId,
    decimal Monto,
    Guid MedioPagoId,
    string UsuarioId,
    Guid? TurnoId = null) : IComando<Guid>;
