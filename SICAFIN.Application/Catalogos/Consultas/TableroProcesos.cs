using SICAFIN.Application.Common;

namespace SICAFIN.Application.Catalogos.Consultas;

public sealed record FilaTableroProcesoDto(
    Guid ProcesoId,
    string Nombre,
    bool Activo,
    DateTime? UltimaEjecucion,
    string? UltimoEstado,
    string? UltimoError);

public sealed record TableroProcesos : IConsulta<IReadOnlyList<FilaTableroProcesoDto>>;
