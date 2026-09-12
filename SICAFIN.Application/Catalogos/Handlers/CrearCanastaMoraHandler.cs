using SICAFIN.Application.Common;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Application.Catalogos.Handlers;

internal sealed class CrearCanastaMoraHandler(
    ICanastaMoraRepositorio canastas,
    IUnitOfWork unitOfWork)
    : IManejadorComando<CrearCanastaMora, Guid>
{
    public async Task<Resultado<Guid>> Handle(CrearCanastaMora comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var existente = await canastas.ObtenerPorCodigoAsync(comando.Codigo.Trim(), ct);
        if (existente is not null)
            return DomainError.Conflict($"Ya existe la canasta '{comando.Codigo}'.");

        try
        {
            var canasta = CanastaMora.Crear(comando.Codigo, comando.Nombre, comando.Orden, comando.Descripcion);
            canasta.EstablecerCreadoPor(comando.UsuarioId.Trim());
            await canastas.AgregarAsync(canasta, ct);
            await unitOfWork.GuardarCambiosAsync(ct);
            return canasta.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.Invalid(ex.Message);
        }
    }
}
