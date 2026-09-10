using SICAFIN.Application.Common;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Application.Catalogos.Handlers;

internal sealed class DesactivarCargoHandler
    : IManejadorComando<DesactivarCargo, Guid>
{
    private readonly ICargoRepositorio _cargos;
    private readonly IUnitOfWork _unitOfWork;

    public DesactivarCargoHandler(ICargoRepositorio cargos, IUnitOfWork unitOfWork)
    {
        _cargos = cargos;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<Guid>> Handle(DesactivarCargo comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var cargo = await _cargos.ObtenerPorIdAsync(comando.CargoId, ct);
        if (cargo is null)
            return DomainError.NotFound("Cargo", comando.CargoId);

        cargo.Desactivar();
        cargo.EstablecerModificadoPor(comando.UsuarioId.Trim());
        _cargos.Actualizar(cargo);
        await _unitOfWork.GuardarCambiosAsync(ct);
        return cargo.Id;
    }
}
