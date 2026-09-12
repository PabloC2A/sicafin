using MediatR;
using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Contabilidad.Handlers;

internal sealed class DesactivarCuentaContableHandler(
    ICuentaContableRepositorio cuentas,
    IAsientoRepositorio asientos,
    IUnitOfWork unitOfWork)
    : IManejadorComando<DesactivarCuentaContable, Guid>
{
    public async Task<Resultado<Guid>> Handle(DesactivarCuentaContable comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.EjecutadoPor))
            return DomainError.Invalid("El usuario que ejecuta es obligatorio.");

        var cuenta = await cuentas.ObtenerPorCodigoAsync(comando.Codigo, ct);
        if (cuenta is null)
            return DomainError.NotFound("Cuenta", comando.Codigo);

        var tieneMovimientos = await asientos.TieneMovimientosAsync(cuenta.Codigo, ct);

        try
        {
            cuenta.Desactivar(tieneMovimientos);
            cuenta.EstablecerModificadoPor(comando.EjecutadoPor.Trim());
            cuentas.Actualizar(cuenta);
            await unitOfWork.GuardarCambiosAsync(ct);
            return cuenta.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
