using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Productos.Comandos;

/// <summary>
/// Habilita un producto de crédito para solicitar y desembolsar. Se rechaza si le falta algún rol contable requerido; el
/// mensaje lista los que faltan. Un producto nuevo, o uno desactivado, queda sin operar hasta que se habilita.
/// </summary>
[RequierePermiso(Permisos.CatalogosGestionar)]
public sealed record HabilitarProductoCredito(Guid ProductoId, string UsuarioId) : IComando<Guid>;
