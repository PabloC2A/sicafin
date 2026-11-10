using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Ahorros.Comandos;

/// <summary>
/// Marca una cuenta activa como inactiva, fuera del lote nocturno: la usa la ventanilla cuando el socio deja de mover la
/// cuenta y el producto sigue la inactividad. Solo una cuenta en actividad normal. Devuelve el identificador de la cuenta.
/// </summary>
[RequierePermiso(Permisos.ContabilidadRegistrar)]
public sealed record MarcarCuentaAhorroInactiva(Guid CuentaId, string UsuarioId) : IComando<Guid>;

/// <summary>
/// Marca una cuenta inactiva como dormida, fuera del lote nocturno. Solo una cuenta inactiva. Devuelve el identificador
/// de la cuenta.
/// </summary>
[RequierePermiso(Permisos.ContabilidadRegistrar)]
public sealed record MarcarCuentaAhorroDormida(Guid CuentaId, string UsuarioId) : IComando<Guid>;

/// <summary>
/// Abandona una cuenta dormida, fuera del lote nocturno: abona el interés causado hasta hoy, pasa el saldo al pasivo
/// por cuentas inactivas, cierra la cuenta y da de baja sus cargos vigentes. Con fondos retenidos o en sobregiro se
/// rechaza. Devuelve el identificador de la cuenta.
/// </summary>
[RequierePermiso(Permisos.ContabilidadRegistrar)]
public sealed record DeclararAbandonoCuentaAhorro(Guid CuentaId, string UsuarioId) : IComando<Guid>;
