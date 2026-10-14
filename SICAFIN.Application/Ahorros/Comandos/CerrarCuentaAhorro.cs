using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Ahorros.Comandos;

/// <summary>
/// Cierra la cuenta de ahorro. Con <paramref name="RetirarSaldo"/> primero abona el interés causado y entrega todo el saldo
/// por ventanilla (<paramref name="MedioPagoId"/> es obligatorio; <paramref name="TurnoId"/> si es efectivo), sin comisión
/// de retiro ni saldo mínimo, y en la misma operación cierra la cuenta. Sin él la cuenta debe estar en cero.
/// </summary>
[RequierePermiso(Permisos.AhorrosOperar)]
public sealed record CerrarCuentaAhorro(
    Guid CuentaId,
    string UsuarioId,
    bool RetirarSaldo = false,
    Guid? MedioPagoId = null,
    Guid? TurnoId = null,
    string? Referencia = null,
    string? Banco = null) : IComando<Guid>;
