using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Contabilidad.Handlers;

internal sealed class ActualizarMapeoActividadFinancieraHandler(
    IMapeoActividadFinancieraRepositorio mapeos,
    ICuentaContableRepositorio cuentas,
    IUnitOfWork unitOfWork)
    : IManejadorComando<ActualizarMapeoActividadFinanciera, Guid>
{
    public async Task<Resultado<Guid>> Handle(ActualizarMapeoActividadFinanciera comando, CancellationToken ct)
    {
        var mapeo = await mapeos.ObtenerPorIdAsync(comando.MapeoId, ct);
        if (mapeo is null)
            return DomainError.NotFound("Mapeo de actividad financiera", comando.MapeoId);

        if (await ValidacionCuentaMapeo.ValidarAsync(
                cuentas, comando.CuentaCodigo, mapeo.Actividad.TiposPermitidos(), ct) is { } errorCuenta)
            return errorCuenta;

        try
        {
            mapeo.CambiarCuenta(comando.CuentaCodigo);
            mapeo.EstablecerModificadoPor(comando.UsuarioId.Trim());
            mapeos.Actualizar(mapeo);
            await unitOfWork.GuardarCambiosAsync(ct);
            return mapeo.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.Invalid(ex.Message);
        }
    }
}

internal sealed class EliminarMapeoActividadFinancieraHandler(
    IMapeoActividadFinancieraRepositorio mapeos,
    IUnitOfWork unitOfWork)
    : IManejadorComando<EliminarMapeoActividadFinanciera, Guid>
{
    public async Task<Resultado<Guid>> Handle(EliminarMapeoActividadFinanciera comando, CancellationToken ct)
    {
        var mapeo = await mapeos.ObtenerPorIdAsync(comando.MapeoId, ct);
        if (mapeo is null)
            return DomainError.NotFound("Mapeo de actividad financiera", comando.MapeoId);

        mapeos.Eliminar(mapeo);
        await unitOfWork.GuardarCambiosAsync(ct);
        return mapeo.Id;
    }
}
