using SICAFIN.Application.Common;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Application.Catalogos.Handlers;

internal sealed class DefinirPropiedadServicioHandler(IServicioExternoRepositorio servicios, IUnitOfWork unitOfWork)
    : IManejadorComando<DefinirPropiedadServicio, Guid>
{
    public async Task<Resultado<Guid>> Handle(DefinirPropiedadServicio comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var servicio = await servicios.ObtenerPorIdAsync(comando.ServicioId, ct);
        if (servicio is null)
            return DomainError.NotFound("Servicio externo", comando.ServicioId);

        try
        {
            servicio.DefinirPropiedad(comando.Clave, comando.Valor, comando.EsSecreto);
            servicio.EstablecerModificadoPor(comando.UsuarioId.Trim());
            servicios.Actualizar(servicio);
            await unitOfWork.GuardarCambiosAsync(ct);
            return servicio.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}

internal sealed class QuitarPropiedadServicioHandler(IServicioExternoRepositorio servicios, IUnitOfWork unitOfWork)
    : IManejadorComando<QuitarPropiedadServicio, Guid>
{
    public async Task<Resultado<Guid>> Handle(QuitarPropiedadServicio comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var servicio = await servicios.ObtenerPorIdAsync(comando.ServicioId, ct);
        if (servicio is null)
            return DomainError.NotFound("Servicio externo", comando.ServicioId);

        try
        {
            servicio.QuitarPropiedad(comando.Clave);
            servicio.EstablecerModificadoPor(comando.UsuarioId.Trim());
            servicios.Actualizar(servicio);
            await unitOfWork.GuardarCambiosAsync(ct);
            return servicio.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}

internal sealed class DefinirParametroProcesoHandler(IProcesoProgramadoRepositorio procesos, IUnitOfWork unitOfWork)
    : IManejadorComando<DefinirParametroProceso, Guid>
{
    public async Task<Resultado<Guid>> Handle(DefinirParametroProceso comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var proceso = await procesos.ObtenerPorIdAsync(comando.ProcesoId, ct);
        if (proceso is null)
            return DomainError.NotFound("Proceso programado", comando.ProcesoId);

        try
        {
            proceso.DefinirParametro(comando.Nombre, comando.Valor, comando.Descripcion);
            proceso.EstablecerModificadoPor(comando.UsuarioId.Trim());
            procesos.Actualizar(proceso);
            await unitOfWork.GuardarCambiosAsync(ct);
            return proceso.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}

internal sealed class QuitarParametroProcesoHandler(IProcesoProgramadoRepositorio procesos, IUnitOfWork unitOfWork)
    : IManejadorComando<QuitarParametroProceso, Guid>
{
    public async Task<Resultado<Guid>> Handle(QuitarParametroProceso comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var proceso = await procesos.ObtenerPorIdAsync(comando.ProcesoId, ct);
        if (proceso is null)
            return DomainError.NotFound("Proceso programado", comando.ProcesoId);

        try
        {
            proceso.QuitarParametro(comando.Nombre);
            proceso.EstablecerModificadoPor(comando.UsuarioId.Trim());
            procesos.Actualizar(proceso);
            await unitOfWork.GuardarCambiosAsync(ct);
            return proceso.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
