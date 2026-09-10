using SICAFIN.Application.Common;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;

namespace SICAFIN.Application.Clientes.Handlers;

internal sealed class AplicarCargoHandler
    : IManejadorComando<AplicarCargo, Guid>
{
    private readonly IClienteRepositorio _clientes;
    private readonly ICargoRepositorio _catalogo;
    private readonly ICargoClienteRepositorio _cargos;
    private readonly IUnitOfWork _unitOfWork;

    public AplicarCargoHandler(
        IClienteRepositorio clientes,
        ICargoRepositorio catalogo,
        ICargoClienteRepositorio cargos,
        IUnitOfWork unitOfWork)
    {
        _clientes = clientes;
        _catalogo = catalogo;
        _cargos = cargos;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<Guid>> Handle(AplicarCargo comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var cliente = await _clientes.ObtenerPorIdAsync(comando.ClienteId, ct);
        if (cliente is null)
            return DomainError.NotFound("Cliente", comando.ClienteId);
        if (!cliente.EstaActivo)
            return DomainError.BusinessRule("Solo se aplican cargos a clientes activos.");

        var cargo = await _catalogo.ObtenerPorIdAsync(comando.CargoId, ct);
        if (cargo is null)
            return DomainError.NotFound("Cargo", comando.CargoId);
        if (!cargo.Activo)
            return DomainError.BusinessRule("El cargo del catálogo no está activo.");

        if (await _cargos.ExistePendienteAsync(cliente.Id, cargo.Id, ct))
            return DomainError.Conflict($"El cliente ya tiene pendiente el cargo '{cargo.Nombre}'.");

        try
        {
            var aplicado = CargoCliente.Aplicar(
                cliente.Id, cargo.Id, cargo.Nombre, cargo.Monto, cargo.EsMulta, comando.FechaVencimiento);
            aplicado.EstablecerCreadoPor(comando.UsuarioId.Trim());
            await _cargos.AgregarAsync(aplicado, ct);
            await _unitOfWork.GuardarCambiosAsync(ct);
            return aplicado.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.Invalid(ex.Message);
        }
    }
}
