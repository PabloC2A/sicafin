using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Domain.Contabilidad;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Contabilidad.Comandos;

/// <summary>
/// Cuenta de un rol contable de un producto de aporte. <see cref="MedioPagoId"/> null = cuenta por defecto del rol;
/// con canal de pago solo aplica a los fondos del aporte.
/// </summary>
[RequierePermiso(Permisos.ContabilidadRegistrar)]
public sealed record CrearMapeoRolAporte(
    Guid ProductoAporteId,
    RolContableAporte Rol,
    string CuentaCodigo,
    Guid? MedioPagoId,
    string UsuarioId
) : IComando<Guid>;

/// <summary>
/// Cambia la cuenta de un rol de aporte ya configurado. Solo afecta a operaciones futuras: los asientos ya publicados
/// conservan las cuentas con que se registraron.
/// </summary>
[RequierePermiso(Permisos.ContabilidadRegistrar)]
public sealed record ActualizarMapeoRolAporte(
    Guid MapeoId,
    string CuentaCodigo,
    string UsuarioId
) : IComando<Guid>;
