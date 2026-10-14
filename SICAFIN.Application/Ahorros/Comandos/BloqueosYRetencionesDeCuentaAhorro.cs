using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Ahorros.Comandos;

/// <summary>
/// Bloquea una cuenta activa: <paramref name="Alcance"/> es <c>Creditos</c> (no admite depósitos), <c>Debitos</c> (no admite
/// retiros) o <c>Total</c>. Frena solo la ventanilla; el interés y los cargos siguen su curso. El motivo es obligatorio.
/// Devuelve el identificador de la cuenta.
/// </summary>
[RequierePermiso(Permisos.AhorrosBloquear)]
public sealed record BloquearCuentaAhorro(Guid CuentaId, string Alcance, string Motivo, string UsuarioId) : IComando<Guid>;

/// <summary>
/// Quita un bloqueo de la cuenta. Exige que ese bloqueo exista: <c>Creditos</c>, <c>Debitos</c> o <c>Total</c> (los dos).
/// </summary>
[RequierePermiso(Permisos.AhorrosBloquear)]
public sealed record DesbloquearCuentaAhorro(Guid CuentaId, string Alcance, string UsuarioId) : IComando<Guid>;

/// <summary>
/// Retiene fondos de la cuenta: bajan lo disponible sin mover el saldo ni asentar. Sin gravamen no puede superar lo
/// disponible; con <paramref name="ConGravamen"/> la cuenta debe haberlo pactado y se limita al gravamen pactado. Devuelve
/// el identificador de la retención.
/// </summary>
[RequierePermiso(Permisos.AhorrosBloquear)]
public sealed record RetenerFondosCuentaAhorro(
    Guid CuentaId, decimal Monto, string Motivo, string UsuarioId, bool ConGravamen = false) : IComando<Guid>;

/// <summary>Libera una retención de fondos vigente. Una retención se libera una sola vez.</summary>
[RequierePermiso(Permisos.AhorrosBloquear)]
public sealed record LiberarFondosCuentaAhorro(Guid CuentaId, Guid RetencionId, string UsuarioId) : IComando<Guid>;
