using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Domain.Common;

namespace SICAFIN.Desktop.Services;

/// <summary>Acceso a procesos con un ámbito independiente para cada consulta o ejecución.</summary>
public interface IProcesosProgramados
{
    Task<Resultado<IReadOnlyList<ProcesoProgramadoDto>>> ListarActivosAsync(CancellationToken ct);
    Task<Resultado<bool>> EjecutarAsync(Guid procesoId, string actor, CancellationToken ct);
}
