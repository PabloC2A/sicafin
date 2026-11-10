using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Common;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Catalogos.Handlers;

internal sealed class CambiarTarifaImpuestoHandler(
    IGrupoImpuestoRepositorio grupos,
    ICuentaContableRepositorio cuentas,
    IFechaOperativa fecha,
    IUnitOfWork unitOfWork)
    : IManejadorComando<CambiarTarifaImpuesto, Guid>
{
    public async Task<Resultado<Guid>> Handle(CambiarTarifaImpuesto comando, CancellationToken ct)
    {
        var grupo = await grupos.ObtenerPorIdAsync(comando.GrupoId, ct);
        if (grupo is null)
            return DomainError.NotFound("Grupo de impuesto", comando.GrupoId);

        // Solo se validan las cuentas que se cambian; las heredadas ya se validaron al crear el tramo.
        foreach (var (codigo, etiqueta) in new[]
                 {
                     (comando.CuentaDebeCodigo, "débito"),
                     (comando.CuentaHaberCodigo, "haber")
                 })
        {
            if (string.IsNullOrWhiteSpace(codigo))
                continue;

            var cuenta = await cuentas.ObtenerPorCodigoAsync(codigo.Trim(), ct);
            if (cuenta is null || !cuenta.Posteable || !cuenta.Activa)
                return DomainError.BusinessRule($"La cuenta {etiqueta} '{codigo}' debe existir y ser Detalle activa.");
        }

        try
        {
            grupo.CambiarTarifa(
                comando.Nombre, comando.Porcentaje, comando.VigenteDesde, fecha.Hoy,
                string.IsNullOrWhiteSpace(comando.CuentaDebeCodigo) ? null : comando.CuentaDebeCodigo,
                string.IsNullOrWhiteSpace(comando.CuentaHaberCodigo) ? null : comando.CuentaHaberCodigo);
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
