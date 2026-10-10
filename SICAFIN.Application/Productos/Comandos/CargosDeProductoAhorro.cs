using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Productos.Comandos;

/// <summary>
/// Asocia un cargo de ahorros a un producto (m_savings_product_charge). Las cuentas que se abran desde ahora lo
/// toman; las que ya existen conservan lo suyo.
/// </summary>
[RequierePermiso(Permisos.CatalogosGestionar)]
public sealed record AsociarCargoAProductoAhorro(Guid ProductoId, Guid CargoId, string UsuarioId) : IComando<Guid>;

/// <summary>Quita un cargo del producto: las cuentas ya abiertas lo conservan.</summary>
[RequierePermiso(Permisos.CatalogosGestionar)]
public sealed record QuitarCargoDeProductoAhorro(Guid ProductoId, Guid CargoId, string UsuarioId) : IComando<Guid>;
