using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Application.Productos.Dtos;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Ahorros.Comandos;

/// <summary>
/// Solicita una cuenta de ahorro: queda pendiente de aprobación y no admite movimientos. Cada ajuste nulo toma lo que
/// dice el producto, que es el techo de lo que la cuenta puede pactar (sobregiro y gravamen no pueden superarlo).
/// </summary>
[RequierePermiso(Permisos.AhorrosOperar)]
public sealed record SolicitarCuentaAhorro(
    Guid ClienteId,
    Guid ProductoAhorroId,
    string UsuarioId,
    TerminosAhorroDto? Ajustes = null,
    decimal? SaldoMinimoApertura = null,
    decimal? TasaInteresAnual = null,
    bool? RetieneImpuesto = null) : IComando<Guid>;

/// <summary>Aprueba la solicitud pendiente: la aprobación es el control de lo pactado en ella.</summary>
[RequierePermiso(Permisos.AhorrosAprobar)]
public sealed record AprobarCuentaAhorro(Guid CuentaId, string UsuarioId) : IComando<Guid>;

/// <summary>Devuelve a pendiente una solicitud aprobada que todavía no se activó.</summary>
[RequierePermiso(Permisos.AhorrosAprobar)]
public sealed record DeshacerAprobacionCuentaAhorro(Guid CuentaId, string UsuarioId) : IComando<Guid>;

/// <summary>Rechaza la solicitud pendiente. El motivo es obligatorio.</summary>
[RequierePermiso(Permisos.AhorrosAprobar)]
public sealed record RechazarCuentaAhorro(Guid CuentaId, string UsuarioId, string Motivo) : IComando<Guid>;

/// <summary>El socio desiste de su solicitud pendiente. El motivo es obligatorio.</summary>
[RequierePermiso(Permisos.AhorrosOperar)]
public sealed record RetirarSolicitudCuentaAhorro(Guid CuentaId, string UsuarioId, string Motivo) : IComando<Guid>;

/// <summary>
/// Activa la cuenta aprobada. Si el producto exige un depósito mínimo de apertura, <paramref name="DepositoInicial"/>
/// lo cubre en la misma operación, junto con los cargos de activación: si no alcanza, la cuenta no se activa.
/// </summary>
[RequierePermiso(Permisos.AhorrosOperar)]
public sealed record ActivarCuentaAhorro(
    Guid CuentaId,
    string UsuarioId,
    decimal? DepositoInicial = null,
    Guid? MedioPagoId = null,
    Guid? TurnoId = null,
    string? Referencia = null,
    string? Banco = null) : IComando<Guid>;
