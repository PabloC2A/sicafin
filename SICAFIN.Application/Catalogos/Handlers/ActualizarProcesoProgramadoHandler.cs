using SICAFIN.Application.Common;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Application.Catalogos.Handlers;

internal sealed class ActualizarProcesoProgramadoHandler
    : IManejadorComando<ActualizarProcesoProgramado, Guid>
{
    private readonly IProcesoProgramadoRepositorio _procesos;
    private readonly IUnitOfWork _unitOfWork;

    public ActualizarProcesoProgramadoHandler(IProcesoProgramadoRepositorio procesos, IUnitOfWork unitOfWork)
    {
        _procesos = procesos;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<Guid>> Handle(ActualizarProcesoProgramado comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var proceso = await _procesos.ObtenerPorIdAsync(comando.ProcesoId, ct);
        if (proceso is null)
            return DomainError.NotFound("Proceso programado", comando.ProcesoId);

        try
        {
            proceso.ActualizarCron(comando.ExpresionCron, comando.ProximaEjecucion);
            if (comando.Activo)
                proceso.Activar();
            else
                proceso.Desactivar();
            proceso.EstablecerModificadoPor(comando.UsuarioId.Trim());
            _procesos.Actualizar(proceso);
            await _unitOfWork.GuardarCambiosAsync(ct);
            return proceso.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.Invalid(ex.Message);
        }
    }
}
