using SICAFIN.Application.Common;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Application.Catalogos.Handlers;

internal sealed class CrearCargoHandler
    : IManejadorComando<CrearCargo, Guid>
{
    private readonly ICargoRepositorio _cargos;
    private readonly IUnitOfWork _unitOfWork;

    public CrearCargoHandler(ICargoRepositorio cargos, IUnitOfWork unitOfWork)
    {
        _cargos = cargos;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<Guid>> Handle(CrearCargo comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");
        if (!Enum.TryParse<AplicaCargoA>(comando.AplicaA, true, out var aplicaA))
            return DomainError.Invalid($"AplicaA '{comando.AplicaA}' no válido (Cliente, Ahorro, Credito).");
        if (!Enum.TryParse<MomentoCargo>(comando.Momento, true, out var momento))
            return DomainError.Invalid($"Momento '{comando.Momento}' no válido (Inscripcion, Manual, Mora).");

        var existente = await _cargos.ObtenerPorNombreAsync(comando.Nombre.Trim(), ct);
        if (existente is not null)
            return DomainError.Conflict($"Ya existe un cargo '{comando.Nombre}'.");

        try
        {
            var cargo = Cargo.Crear(comando.Nombre, comando.Monto, aplicaA, momento, comando.EsMulta, comando.Descripcion);
            cargo.EstablecerCreadoPor(comando.UsuarioId.Trim());
            await _cargos.AgregarAsync(cargo, ct);
            await _unitOfWork.GuardarCambiosAsync(ct);
            return cargo.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.Invalid(ex.Message);
        }
    }
}
