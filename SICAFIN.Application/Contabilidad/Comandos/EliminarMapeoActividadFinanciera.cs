using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Contabilidad.Comandos;

/// <summary>
/// Elimina la cuenta de una actividad financiera (Fineract también permite borrarla). Mientras no se
/// vuelva a configurar, las operaciones que dependen de esa actividad se rechazan.
/// </summary>
[RequierePermiso(Permisos.ContabilidadRegistrar)]
public sealed record EliminarMapeoActividadFinanciera(
    Guid MapeoId,
    string UsuarioId
) : IComando<Guid>;
