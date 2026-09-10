using SICAFIN.Application.Common;

namespace SICAFIN.Application.Catalogos.Consultas;

public sealed record ListarProcesosProgramados(bool SoloActivos = false) : IConsulta<IReadOnlyList<Dtos.ProcesoProgramadoDto>>;

public sealed record ListarEjecucionesProceso(Guid ProcesoId, int Tope = 50) : IConsulta<IReadOnlyList<Dtos.EjecucionProcesoDto>>;
