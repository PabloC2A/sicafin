using MediatR;
using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Contabilidad.Handlers;

internal sealed class DesactivarCuentaContableHandler
    : IManejadorComando<DesactivarCuentaContable, Guid>
{
    private readonly ICuentaContableRepositorio _cuentas;
    private readonly IAsientoRepositorio _asientos;
    private readonly IUnitOfWork _unitOfWork;

    public DesactivarCuentaContableHandler(
        ICuentaContableRepositorio cuentas,
        IAsientoRepositorio asientos,
        IUnitOfWork unitOfWork)
    {
        _cuentas = cuentas;
        _asientos = asientos;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<Guid>> Handle(DesactivarCuentaContable comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.EjecutadoPor))
            return DomainError.Invalid("El usuario que ejecuta es obligatorio.");

        var cuenta = await _cuentas.ObtenerPorCodigoAsync(comando.Codigo, ct);
        if (cuenta is null)
            return DomainError.NotFound("Cuenta", comando.Codigo);

        var tieneMovimientos = await _asientos.TieneMovimientosAsync(cuenta.Codigo, ct);

        try
        {
            cuenta.Desactivar(tieneMovimientos);
            cuenta.EstablecerModificadoPor(comando.EjecutadoPor.Trim());
            _cuentas.Actualizar(cuenta);
            await _unitOfWork.GuardarCambiosAsync(ct);
            return cuenta.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
