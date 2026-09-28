using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Catalogos.Consultas;

public sealed record FilaTableroProcesoDto(
    Guid ProcesoId,
    string Nombre,
    bool Activo,
    DateTime? UltimaEjecucion,
    string? UltimoEstado,
    string? UltimoError);

[RequierePermiso(Permisos.CatalogosGestionar)]
public sealed record TableroProcesos : IConsulta<IReadOnlyList<FilaTableroProcesoDto>>;
