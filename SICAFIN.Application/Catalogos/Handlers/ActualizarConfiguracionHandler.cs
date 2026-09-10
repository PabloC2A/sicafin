using SICAFIN.Application.Common;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Application.Catalogos.Handlers;

internal sealed class ActualizarConfiguracionHandler
    : IManejadorComando<ActualizarConfiguracion, Guid>
{
    private readonly IConfiguracionRepositorio _configuraciones;
    private readonly IUnitOfWork _unitOfWork;

    public ActualizarConfiguracionHandler(IConfiguracionRepositorio configuraciones, IUnitOfWork unitOfWork)
    {
        _configuraciones = configuraciones;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<Guid>> Handle(ActualizarConfiguracion comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.Clave))
            return DomainError.Invalid("La clave es obligatoria.");
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var configuracion = await _configuraciones.ObtenerPorClaveAsync(comando.Clave, ct);
        if (configuracion is null)
            return DomainError.NotFound("Configuración", comando.Clave.Trim());

        try
        {
            configuracion.Actualizar(comando.Valor, comando.Descripcion);
            configuracion.EstablecerModificadoPor(comando.UsuarioId.Trim());
            _configuraciones.Actualizar(configuracion);
            await _unitOfWork.GuardarCambiosAsync(ct);
            return configuracion.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
