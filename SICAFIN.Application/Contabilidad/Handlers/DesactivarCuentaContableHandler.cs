using MediatR;
using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Contabilidad.Handlers;

/// <summary>
/// Desactiva una cuenta: lo único que lo impide es que esté asignada a un mapeo. Una cuenta con
/// movimientos se puede desactivar; la historia queda y solo se deja de asentar en ella.
/// </summary>
internal sealed class DesactivarCuentaContableHandler(
    ICuentaContableRepositorio cuentas,
    IUnitOfWork unitOfWork)
    : IManejadorComando<DesactivarCuentaContable, Guid>
{
    public async Task<Resultado<Guid>> Handle(DesactivarCuentaContable comando, CancellationToken ct)
    {
        var cuenta = await cuentas.ObtenerPorCodigoAsync(comando.Codigo, ct);
        if (cuenta is null)
            return DomainError.NotFound("Cuenta", comando.Codigo);

        // Una cuenta asignada a un mapeo dejaría de poder usarse y toda operación que dependa de él se rechazaría.
        if (await cuentas.EstaAsignadaAMapeoAsync(cuenta.Codigo, ct))
            return DomainError.BusinessRule(
                $"La cuenta '{cuenta.Codigo}' está asignada a un mapeo contable (rol de un producto de ahorro, de crédito o de aporte, actividad financiera, cuenta de ingreso de un cargo o tramo de impuesto). Reasigne el mapeo antes de desactivarla.");

        cuenta.Desactivar();
        cuenta.EstablecerModificadoPor(comando.EjecutadoPor.Trim());
        cuentas.Actualizar(cuenta);
        await unitOfWork.GuardarCambiosAsync(ct);
        return cuenta.Id;
    }
}
