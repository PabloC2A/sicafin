using SICAFIN.Application.Common;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Application.Catalogos.Handlers;

internal sealed class DefinirPropiedadServicioHandler
    : IManejadorComando<DefinirPropiedadServicio, Guid>
{
    private readonly IServicioExternoRepositorio _servicios;
    private readonly IUnitOfWork _unitOfWork;

    public DefinirPropiedadServicioHandler(IServicioExternoRepositorio servicios, IUnitOfWork unitOfWork)
    {
        _servicios = servicios;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<Guid>> Handle(DefinirPropiedadServicio comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var servicio = await _servicios.ObtenerPorIdAsync(comando.ServicioId, ct);
        if (servicio is null)
            return DomainError.NotFound("Servicio externo", comando.ServicioId);

        try
        {
            servicio.DefinirPropiedad(comando.Clave, comando.Valor, comando.EsSecreto);
            servicio.EstablecerModificadoPor(comando.UsuarioId.Trim());
            _servicios.Actualizar(servicio);
            await _unitOfWork.GuardarCambiosAsync(ct);
            return servicio.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}

internal sealed class QuitarPropiedadServicioHandler
    : IManejadorComando<QuitarPropiedadServicio, Guid>
{
    private readonly IServicioExternoRepositorio _servicios;
    private readonly IUnitOfWork _unitOfWork;

    public QuitarPropiedadServicioHandler(IServicioExternoRepositorio servicios, IUnitOfWork unitOfWork)
    {
        _servicios = servicios;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<Guid>> Handle(QuitarPropiedadServicio comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var servicio = await _servicios.ObtenerPorIdAsync(comando.ServicioId, ct);
        if (servicio is null)
            return DomainError.NotFound("Servicio externo", comando.ServicioId);

        try
        {
            servicio.QuitarPropiedad(comando.Clave);
            servicio.EstablecerModificadoPor(comando.UsuarioId.Trim());
            _servicios.Actualizar(servicio);
            await _unitOfWork.GuardarCambiosAsync(ct);
            return servicio.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}

internal sealed class DefinirParametroProcesoHandler
    : IManejadorComando<DefinirParametroProceso, Guid>
{
    private readonly IProcesoProgramadoRepositorio _procesos;
    private readonly IUnitOfWork _unitOfWork;

    public DefinirParametroProcesoHandler(IProcesoProgramadoRepositorio procesos, IUnitOfWork unitOfWork)
    {
        _procesos = procesos;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<Guid>> Handle(DefinirParametroProceso comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var proceso = await _procesos.ObtenerPorIdAsync(comando.ProcesoId, ct);
        if (proceso is null)
            return DomainError.NotFound("Proceso programado", comando.ProcesoId);

        try
        {
            proceso.DefinirParametro(comando.Nombre, comando.Valor, comando.Descripcion);
            proceso.EstablecerModificadoPor(comando.UsuarioId.Trim());
            _procesos.Actualizar(proceso);
            await _unitOfWork.GuardarCambiosAsync(ct);
            return proceso.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}

internal sealed class QuitarParametroProcesoHandler
    : IManejadorComando<QuitarParametroProceso, Guid>
{
    private readonly IProcesoProgramadoRepositorio _procesos;
    private readonly IUnitOfWork _unitOfWork;

    public QuitarParametroProcesoHandler(IProcesoProgramadoRepositorio procesos, IUnitOfWork unitOfWork)
    {
        _procesos = procesos;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<Guid>> Handle(QuitarParametroProceso comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var proceso = await _procesos.ObtenerPorIdAsync(comando.ProcesoId, ct);
        if (proceso is null)
            return DomainError.NotFound("Proceso programado", comando.ProcesoId);

        try
        {
            proceso.QuitarParametro(comando.Nombre);
            proceso.EstablecerModificadoPor(comando.UsuarioId.Trim());
            _procesos.Actualizar(proceso);
            await _unitOfWork.GuardarCambiosAsync(ct);
            return proceso.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
