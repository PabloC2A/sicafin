using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Productos.Comandos;

/// <summary>
/// Cambia la retención de impuesto de un producto. Solo afecta a las cuentas que se abran desde ahora: cada cuenta
/// conserva la retención que copió al abrirse (para cambiar una cuenta ya abierta, ver ActualizarRetencionCuentaAhorro).
/// Si el producto deja de retener se borra su grupo; si retiene y no se indica grupo se usa el de la renta.
/// </summary>
[RequierePermiso(Permisos.CatalogosGestionar)]
public sealed record ActualizarRetencionProductoAhorro(
    Guid ProductoId,
    bool RetieneImpuesto,
    Guid? GrupoImpuestoId,
    string UsuarioId) : IComando<Guid>;
