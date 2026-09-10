using SICAFIN.Application.Common;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Application.Catalogos.Handlers;

internal sealed class FinalizarEjecucionProcesoHandler
    : IManejadorComando<FinalizarEjecucionProceso, Guid>
{
    private readonly IEjecucionProcesoRepositorio _ejecuciones;
    private readonly IProcesoProgramadoRepositorio _procesos;
    private readonly IUnitOfWork _unitOfWork;

    public FinalizarEjecucionProcesoHandler(
        IEjecucionProcesoRepositorio ejecuciones,
        IProcesoProgramadoRepositorio procesos,
        IUnitOfWork unitOfWork)
    {
        _ejecuciones = ejecuciones;
        _procesos = procesos;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<Guid>> Handle(FinalizarEjecucionProceso comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var ejecucion = await _ejecuciones.ObtenerPorIdAsync(comando.EjecucionId, ct);
        if (ejecucion is null)
            return DomainError.NotFound("Ejecución de proceso", comando.EjecucionId);

        try
        {
            ejecucion.Finalizar(comando.Ok, comando.Error);
            ejecucion.EstablecerModificadoPor(comando.UsuarioId.Trim());
            _ejecuciones.Actualizar(ejecucion);

            var proceso = await _procesos.ObtenerPorIdAsync(ejecucion.ProcesoId, ct);
            if (proceso is not null && ejecucion.Fin.HasValue)
            {
                proceso.RegistrarCorrida(ejecucion.Fin.Value);
                _procesos.Actualizar(proceso);
            }

            await _unitOfWork.GuardarCambiosAsync(ct);
            return ejecucion.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
