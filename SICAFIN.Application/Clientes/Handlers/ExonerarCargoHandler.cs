using SICAFIN.Application.Common;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;

namespace SICAFIN.Application.Clientes.Handlers;

internal sealed class ExonerarCargoHandler(
    ICargoClienteRepositorio cargos,
    IMedioPagoRepositorio medios,
    IUnitOfWork unitOfWork,
    IFechaOperativa fecha)
    : IManejadorComando<ExonerarCargo, Guid>
{
    public async Task<Resultado<Guid>> Handle(ExonerarCargo comando, CancellationToken ct)
    {
        var cargo = await cargos.ObtenerPorIdAsync(comando.CargoClienteId, ct);
        if (cargo is null)
            return DomainError.NotFound("Cargo del cliente", comando.CargoClienteId);

        var medio = await medios.ObtenerPorIdAsync(comando.MedioPagoId, ct);
        if (medio is null)
            return DomainError.NotFound("Medio de pago", comando.MedioPagoId);

        try
        {
            cargo.Exonerar(comando.Monto, comando.Motivo.Trim(), medio.Id, comando.UsuarioId.Trim(), fechaValor: fecha.Hoy);
            cargo.EstablecerModificadoPor(comando.UsuarioId.Trim());
            cargos.Actualizar(cargo);
            await unitOfWork.GuardarCambiosAsync(ct);
            return cargo.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
