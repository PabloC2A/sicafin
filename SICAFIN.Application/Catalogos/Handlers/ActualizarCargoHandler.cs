using SICAFIN.Application.Common;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Application.Catalogos.Handlers;

internal sealed class ActualizarCargoHandler
    : IManejadorComando<ActualizarCargo, Guid>
{
    private readonly ICargoRepositorio _cargos;
    private readonly IUnitOfWork _unitOfWork;

    public ActualizarCargoHandler(ICargoRepositorio cargos, IUnitOfWork unitOfWork)
    {
        _cargos = cargos;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<Guid>> Handle(ActualizarCargo comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var cargo = await _cargos.ObtenerPorIdAsync(comando.CargoId, ct);
        if (cargo is null)
            return DomainError.NotFound("Cargo", comando.CargoId);

        try
        {
            cargo.Actualizar(comando.Monto, comando.Descripcion);
            cargo.EstablecerModificadoPor(comando.UsuarioId.Trim());
            _cargos.Actualizar(cargo);
            await _unitOfWork.GuardarCambiosAsync(ct);
            return cargo.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
