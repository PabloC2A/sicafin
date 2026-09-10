using SICAFIN.Application.Common;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Application.Catalogos.Handlers;

internal sealed class RegistrarEjecucionProcesoHandler
    : IManejadorComando<RegistrarEjecucionProceso, Guid>
{
    private readonly IEjecucionProcesoRepositorio _ejecuciones;
    private readonly IProcesoProgramadoRepositorio _procesos;
    private readonly IUnitOfWork _unitOfWork;

    public RegistrarEjecucionProcesoHandler(
        IEjecucionProcesoRepositorio ejecuciones,
        IProcesoProgramadoRepositorio procesos,
        IUnitOfWork unitOfWork)
    {
        _ejecuciones = ejecuciones;
        _procesos = procesos;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<Guid>> Handle(RegistrarEjecucionProceso comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var proceso = await _procesos.ObtenerPorIdAsync(comando.ProcesoId, ct);
        if (proceso is null)
            return DomainError.NotFound("Proceso programado", comando.ProcesoId);
        if (!proceso.Activo)
            return DomainError.BusinessRule($"El proceso '{proceso.Nombre}' está desactivado.");

        try
        {
            var ejecucion = EjecucionProceso.Iniciar(comando.ProcesoId, comando.Parametros);
            ejecucion.EstablecerCreadoPor(comando.UsuarioId.Trim());
            await _ejecuciones.AgregarAsync(ejecucion, ct);
            await _unitOfWork.GuardarCambiosAsync(ct);
            return ejecucion.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.Invalid(ex.Message);
        }
    }
}
