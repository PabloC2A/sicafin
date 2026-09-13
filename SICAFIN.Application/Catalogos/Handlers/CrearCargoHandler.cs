using SICAFIN.Application.Common;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Application.Catalogos.Handlers;

internal sealed class CrearCargoHandler(
    ICargoRepositorio cargos,
    IUnitOfWork unitOfWork)
    : IManejadorComando<CrearCargo, Guid>
{
    public async Task<Resultado<Guid>> Handle(CrearCargo comando, CancellationToken ct)
    {
        var aplicaA = Enum.Parse<AplicaCargoA>(comando.AplicaA, true);
        var momento = Enum.Parse<MomentoCargo>(comando.Momento, true);

        var existente = await cargos.ObtenerPorNombreAsync(comando.Nombre.Trim(), ct);
        if (existente is not null)
            return DomainError.Conflict($"Ya existe un cargo '{comando.Nombre}'.");

        try
        {
            var cargo = Cargo.Crear(comando.Nombre, comando.Monto, aplicaA, momento, comando.EsMulta, comando.Descripcion);
            cargo.EstablecerCreadoPor(comando.UsuarioId.Trim());
            await cargos.AgregarAsync(cargo, ct);
            await unitOfWork.GuardarCambiosAsync(ct);
            return cargo.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.Invalid(ex.Message);
        }
    }
}
