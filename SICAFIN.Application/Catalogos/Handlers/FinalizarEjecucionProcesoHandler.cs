using SICAFIN.Application.Common;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Application.Catalogos.Handlers;

internal sealed class FinalizarEjecucionProcesoHandler(
    IEjecucionProcesoRepositorio ejecuciones,
    IProcesoProgramadoRepositorio procesos,
    IUnitOfWork unitOfWork)
    : IManejadorComando<FinalizarEjecucionProceso, Guid>
{
    public async Task<Resultado<Guid>> Handle(FinalizarEjecucionProceso comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var ejecucion = await ejecuciones.ObtenerPorIdAsync(comando.EjecucionId, ct);
        if (ejecucion is null)
            return DomainError.NotFound("Ejecución de proceso", comando.EjecucionId);

        try
        {
            ejecucion.Finalizar(comando.Ok, comando.Error);
            ejecucion.EstablecerModificadoPor(comando.UsuarioId.Trim());
            ejecuciones.Actualizar(ejecucion);

            var proceso = await procesos.ObtenerPorIdAsync(ejecucion.ProcesoId, ct);
            if (proceso is not null && ejecucion.Fin.HasValue)
            {
                proceso.RegistrarCorrida(ejecucion.Fin.Value);
                procesos.Actualizar(proceso);
            }

            await unitOfWork.GuardarCambiosAsync(ct);
            return ejecucion.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
