using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Productos.Comandos;

/// <summary>
/// Habilita un producto de ahorro para abrir cuentas. Se rechaza si le falta algún rol contable requerido; el mensaje
/// lista los que faltan. Un producto nuevo, o uno desactivado, queda sin operar hasta que se habilita.
/// </summary>
[RequierePermiso(Permisos.CatalogosGestionar)]
public sealed record HabilitarProductoAhorro(Guid ProductoId, string UsuarioId) : IComando<Guid>;
