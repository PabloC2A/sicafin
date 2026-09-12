using SICAFIN.Application.Common;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Catalogos.Handlers;

internal sealed class AgregarTramoImpuestoHandler(
    IGrupoImpuestoRepositorio grupos,
    ICuentaContableRepositorio cuentas,
    IUnitOfWork unitOfWork)
    : IManejadorComando<AgregarTramoImpuesto, Guid>
{
    public async Task<Resultado<Guid>> Handle(AgregarTramoImpuesto comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var grupo = await grupos.ObtenerPorIdAsync(comando.GrupoId, ct);
        if (grupo is null)
            return DomainError.NotFound("Grupo de impuesto", comando.GrupoId);

        var debe = await cuentas.ObtenerPorCodigoAsync(comando.CuentaDebeCodigo.Trim(), ct);
        if (debe is null || !debe.Posteable || !debe.Activa)
            return DomainError.BusinessRule($"La cuenta débito '{comando.CuentaDebeCodigo}' debe existir y ser Detalle activa.");

        var haber = await cuentas.ObtenerPorCodigoAsync(comando.CuentaHaberCodigo.Trim(), ct);
        if (haber is null || !haber.Posteable || !haber.Activa)
            return DomainError.BusinessRule($"La cuenta haber '{comando.CuentaHaberCodigo}' debe existir y ser Detalle activa.");

        try
        {
            grupo.AgregarTramo(
                comando.Nombre, comando.Porcentaje, comando.VigenteDesde, comando.VigenteHasta,
                comando.CuentaDebeCodigo, comando.CuentaHaberCodigo);
            grupo.EstablecerModificadoPor(comando.UsuarioId.Trim());
            grupos.Actualizar(grupo);
            await unitOfWork.GuardarCambiosAsync(ct);
            return grupo.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
