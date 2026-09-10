using SICAFIN.Application.Common;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Application.Catalogos.Handlers;

internal sealed class ActualizarServicioExternoHandler
    : IManejadorComando<ActualizarServicioExterno, Guid>
{
    private readonly IServicioExternoRepositorio _servicios;
    private readonly IUnitOfWork _unitOfWork;

    public ActualizarServicioExternoHandler(IServicioExternoRepositorio servicios, IUnitOfWork unitOfWork)
    {
        _servicios = servicios;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<Guid>> Handle(ActualizarServicioExterno comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var servicio = await _servicios.ObtenerPorIdAsync(comando.ServicioId, ct);
        if (servicio is null)
            return DomainError.NotFound("Servicio externo", comando.ServicioId);

        try
        {
            servicio.Actualizar(comando.Endpoint, comando.Parametros);
            if (comando.Habilitado)
                servicio.Habilitar();
            else
                servicio.Deshabilitar();
            servicio.EstablecerModificadoPor(comando.UsuarioId.Trim());
            _servicios.Actualizar(servicio);
            await _unitOfWork.GuardarCambiosAsync(ct);
            return servicio.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.Invalid(ex.Message);
        }
    }
}
