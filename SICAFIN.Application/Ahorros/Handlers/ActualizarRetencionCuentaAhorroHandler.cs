using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Common;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;

namespace SICAFIN.Application.Ahorros.Handlers;

internal sealed class ActualizarRetencionCuentaAhorroHandler(
    ICuentaAhorroRepositorio cuentas,
    IGrupoImpuestoRepositorio grupos,
    IUnitOfWork unitOfWork)
    : IManejadorComando<ActualizarRetencionCuentaAhorro, Guid>
{
    public async Task<Resultado<Guid>> Handle(ActualizarRetencionCuentaAhorro comando, CancellationToken ct)
    {
        var cuenta = await cuentas.ObtenerPorIdAsync(comando.CuentaId, ct);
        if (cuenta is null)
            return DomainError.NotFound("Cuenta de ahorros", comando.CuentaId);

        try
        {
            // Encenderla con un grupo que ya no sirve dejaría la cuenta rechazando cada corrida de interés.
            if (comando.RetieneImpuesto && cuenta.GrupoImpuestoId is { } grupoId)
            {
                var grupo = await grupos.ObtenerPorIdAsync(grupoId, ct);
                if (grupo is null)
                    return DomainError.NotFound("Grupo de impuesto", grupoId);

                grupo.ExigirUsable();
            }

            cuenta.ConfigurarRetencion(comando.RetieneImpuesto);
            cuenta.EstablecerModificadoPor(comando.UsuarioId.Trim());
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
