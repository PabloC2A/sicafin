using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Catalogos.Consultas;

[AccesoAutenticado]
public sealed record ListarProcesosProgramados(bool SoloActivos = false) : IConsulta<IReadOnlyList<Dtos.ProcesoProgramadoDto>>;

[RequierePermiso(Permisos.CatalogosGestionar)]
public sealed record ListarEjecucionesProceso(Guid ProcesoId, int Tope = 50) : IConsulta<IReadOnlyList<Dtos.EjecucionProcesoDto>>;
