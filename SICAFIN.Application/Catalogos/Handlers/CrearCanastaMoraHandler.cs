using SICAFIN.Application.Common;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Application.Catalogos.Handlers;

internal sealed class CrearCanastaMoraHandler
    : IManejadorComando<CrearCanastaMora, Guid>
{
    private readonly ICanastaMoraRepositorio _canastas;
    private readonly IUnitOfWork _unitOfWork;

    public CrearCanastaMoraHandler(ICanastaMoraRepositorio canastas, IUnitOfWork unitOfWork)
    {
        _canastas = canastas;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<Guid>> Handle(CrearCanastaMora comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var existente = await _canastas.ObtenerPorCodigoAsync(comando.Codigo.Trim(), ct);
        if (existente is not null)
            return DomainError.Conflict($"Ya existe la canasta '{comando.Codigo}'.");

        try
        {
            var canasta = CanastaMora.Crear(comando.Codigo, comando.Nombre, comando.Orden, comando.Descripcion);
            canasta.EstablecerCreadoPor(comando.UsuarioId.Trim());
            await _canastas.AgregarAsync(canasta, ct);
            await _unitOfWork.GuardarCambiosAsync(ct);
            return canasta.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.Invalid(ex.Message);
        }
    }
}
