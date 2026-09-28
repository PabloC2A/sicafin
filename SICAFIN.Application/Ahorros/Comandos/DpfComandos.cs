using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Ahorros.Comandos;

/// <summary>
/// Constituye un depósito a plazo: abre la cuenta con vencimiento,
/// deposita el monto y lo contabiliza. El plazo en días es obligatorio
/// y debe coincidir con el del producto (PlazoMeses × 30).
/// </summary>
[RequierePermiso(Permisos.AhorrosOperar)]
public sealed record ConstituirDpf(
    Guid ClienteId,
    Guid ProductoAhorroId,
    decimal Monto,
    int PlazoDias,
    Guid MedioPagoId,
    Guid? TurnoId,
    string UsuarioId,
    string? Referencia = null,
    string? Banco = null) : IComando<Guid>;

/// <summary>
/// Liquida un DPF vencido en la misma cuenta: capitaliza el interés
/// pendiente (con retención), retira el total y cierra la cuenta.
/// </summary>
[RequierePermiso(Permisos.AhorrosOperar)]
public sealed record LiquidarDpf(
    Guid CuentaId,
    Guid MedioPagoId,
    Guid? TurnoId,
    string UsuarioId,
    string? Referencia = null,
    string? Banco = null) : IComando<decimal>;
