using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Contabilidad.Handlers;

internal sealed class ActualizarMapeoRolProductoHandler(
    IMapeoRolProductoRepositorio mapeos,
    ICuentaContableRepositorio cuentas,
    IUnitOfWork unitOfWork)
    : IManejadorComando<ActualizarMapeoRolProducto, Guid>
{
    public async Task<Resultado<Guid>> Handle(ActualizarMapeoRolProducto comando, CancellationToken ct)
    {
        var mapeo = await mapeos.ObtenerPorIdAsync(comando.MapeoId, ct);
        if (mapeo is null)
            return DomainError.NotFound("Mapeo de rol de producto", comando.MapeoId);

        if (await ValidacionCuentaMapeo.ValidarAsync(
                cuentas, comando.CuentaCodigo, mapeo.Rol.TiposPermitidos(), ct) is { } errorCuenta)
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
