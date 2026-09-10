using SICAFIN.Application.Common;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;

namespace SICAFIN.Application.Clientes.Handlers;

internal sealed class ExonerarCargoHandler
    : IManejadorComando<ExonerarCargo, Guid>
{
    private readonly ICargoClienteRepositorio _cargos;
    private readonly IMedioPagoRepositorio _medios;
    private readonly IUnitOfWork _unitOfWork;

    public ExonerarCargoHandler(
        ICargoClienteRepositorio cargos,
        IMedioPagoRepositorio medios,
        IUnitOfWork unitOfWork)
    {
        _cargos = cargos;
        _medios = medios;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<Guid>> Handle(ExonerarCargo comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");
        if (string.IsNullOrWhiteSpace(comando.Motivo))
            return DomainError.Invalid("La exoneración exige motivo.");

        var cargo = await _cargos.ObtenerPorIdAsync(comando.CargoClienteId, ct);
        if (cargo is null)
            return DomainError.NotFound("Cargo del cliente", comando.CargoClienteId);

        var medio = await _medios.ObtenerPorIdAsync(comando.MedioPagoId, ct);
        if (medio is null)
            return DomainError.NotFound("Medio de pago", comando.MedioPagoId);

        try
        {
            cargo.Exonerar(comando.Monto, comando.Motivo.Trim(), medio.Id, comando.UsuarioId.Trim());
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
