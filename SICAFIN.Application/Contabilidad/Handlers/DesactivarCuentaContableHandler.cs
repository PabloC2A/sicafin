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
        var cuenta = await cuentas.ObtenerPorCodigoAsync(comando.Codigo, ct);
        if (cuenta is null)
            return DomainError.NotFound("Cuenta", comando.Codigo);

        var tieneMovimientos = await asientos.TieneMovimientosAsync(cuenta.Codigo, ct);

        // Una cuenta asignada a un mapeo dejaría de poder usarse y toda operación que dependa de él se rechazaría.
        if (!tieneMovimientos && await cuentas.EstaAsignadaAMapeoAsync(cuenta.Codigo, ct))
            return DomainError.BusinessRule(
                $"La cuenta '{cuenta.Codigo}' está asignada a un mapeo contable (rol de producto, actividad financiera, operación, cuenta de ingreso de un cargo o tramo de impuesto). Reasigne el mapeo antes de desactivarla.");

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
