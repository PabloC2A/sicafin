using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Domain.Contabilidad;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Contabilidad.Comandos;

/// <summary>
/// Cuenta de un rol contable de un producto de ahorro. <see cref="MedioPagoId"/> null = cuenta por defecto del rol;
/// con canal de pago solo aplica a la referencia de fondos.
/// </summary>
[RequierePermiso(Permisos.ContabilidadRegistrar)]
public sealed record CrearMapeoRolProducto(
    Guid ProductoId,
    RolContableAhorro Rol,
    string CuentaCodigo,
    Guid? MedioPagoId,
    string UsuarioId
) : IComando<Guid>;
