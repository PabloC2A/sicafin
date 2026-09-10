using SICAFIN.Application.Common;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Application.Catalogos.Handlers;

internal sealed class CrearGrupoImpuestoHandler
    : IManejadorComando<CrearGrupoImpuesto, Guid>
{
    private readonly IGrupoImpuestoRepositorio _grupos;
    private readonly IUnitOfWork _unitOfWork;

    public CrearGrupoImpuestoHandler(IGrupoImpuestoRepositorio grupos, IUnitOfWork unitOfWork)
    {
        _grupos = grupos;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<Guid>> Handle(CrearGrupoImpuesto comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var existente = await _grupos.ObtenerPorNombreAsync(comando.Nombre.Trim(), ct);
        if (existente is not null)
            return DomainError.Conflict($"Ya existe el grupo de impuesto '{comando.Nombre}'.");

        try
        {
            var grupo = GrupoImpuesto.Crear(comando.Nombre, comando.Descripcion);
            grupo.EstablecerCreadoPor(comando.UsuarioId.Trim());
            await _grupos.AgregarAsync(grupo, ct);
            await _unitOfWork.GuardarCambiosAsync(ct);
            return grupo.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.Invalid(ex.Message);
        }
    }
}
