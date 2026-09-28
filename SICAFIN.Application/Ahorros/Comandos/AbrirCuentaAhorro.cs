using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Ahorros.Comandos;

/// <summary>
/// Abre la libreta y, si se indica <paramref name="DepositoInicial"/>, registra el
/// depósito inicial en la MISMA transacción: si el depósito falla, no se abre la cuenta.
/// </summary>
[RequierePermiso(Permisos.AhorrosOperar)]
public sealed record AbrirCuentaAhorro(
    Guid ClienteId,
    Guid ProductoAhorroId,
    string UsuarioId,
    decimal? DepositoInicial = null,
    Guid? MedioPagoId = null,
    Guid? TurnoId = null) : IComando<Guid>;
