using SICAFIN.Application.Common;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Catalogos.Handlers;

internal sealed class AgregarTramoImpuestoHandler
    : IManejadorComando<AgregarTramoImpuesto, Guid>
{
    private readonly IGrupoImpuestoRepositorio _grupos;
    private readonly ICuentaContableRepositorio _cuentas;
    private readonly IUnitOfWork _unitOfWork;

    public AgregarTramoImpuestoHandler(
        IGrupoImpuestoRepositorio grupos,
        ICuentaContableRepositorio cuentas,
        IUnitOfWork unitOfWork)
    {
        _grupos = grupos;
        _cuentas = cuentas;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<Guid>> Handle(AgregarTramoImpuesto comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var grupo = await _grupos.ObtenerPorIdAsync(comando.GrupoId, ct);
        if (grupo is null)
            return DomainError.NotFound("Grupo de impuesto", comando.GrupoId);

        var debe = await _cuentas.ObtenerPorCodigoAsync(comando.CuentaDebeCodigo.Trim(), ct);
        if (debe is null || !debe.Posteable || !debe.Activa)
            return DomainError.BusinessRule($"La cuenta débito '{comando.CuentaDebeCodigo}' debe existir y ser Detalle activa.");

        var haber = await _cuentas.ObtenerPorCodigoAsync(comando.CuentaHaberCodigo.Trim(), ct);
        if (haber is null || !haber.Posteable || !haber.Activa)
            return DomainError.BusinessRule($"La cuenta haber '{comando.CuentaHaberCodigo}' debe existir y ser Detalle activa.");

        try
        {
            grupo.AgregarTramo(
                comando.Nombre, comando.Porcentaje, comando.VigenteDesde, comando.VigenteHasta,
                comando.CuentaDebeCodigo, comando.CuentaHaberCodigo);
            grupo.EstablecerModificadoPor(comando.UsuarioId.Trim());
            _grupos.Actualizar(grupo);
            await _unitOfWork.GuardarCambiosAsync(ct);
            return grupo.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
