using SICAFIN.Application.Common;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Common;

namespace SICAFIN.Application.Ahorros.Handlers;

internal sealed class CerrarCuentaAhorroHandler
    : IManejadorComando<CerrarCuentaAhorro, Guid>
{
    private readonly ICuentaAhorroRepositorio _cuentas;
    private readonly IUnitOfWork _unitOfWork;

    public CerrarCuentaAhorroHandler(ICuentaAhorroRepositorio cuentas, IUnitOfWork unitOfWork)
    {
        _cuentas = cuentas;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<Guid>> Handle(CerrarCuentaAhorro comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario que cierra es obligatorio.");

        var cuenta = await _cuentas.ObtenerPorIdAsync(comando.CuentaId, ct);
        if (cuenta is null)
            return DomainError.NotFound("Cuenta de ahorro", comando.CuentaId);

        try
        {
            cuenta.Cerrar(comando.UsuarioId.Trim());
            cuenta.EstablecerModificadoPor(comando.UsuarioId.Trim());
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
