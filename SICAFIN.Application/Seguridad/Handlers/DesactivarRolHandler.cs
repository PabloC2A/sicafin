using MediatR;
using SICAFIN.Application.Common;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Application.Seguridad.Handlers;

internal sealed class DesactivarRolHandler
    : IManejadorComando<DesactivarRol, Guid>
{
    private readonly IRolRepositorio _roles;
    private readonly IUsuarioRepositorio _usuarios;
    private readonly IUnitOfWork _unitOfWork;

    public DesactivarRolHandler(
        IRolRepositorio roles,
        IUsuarioRepositorio usuarios,
        IUnitOfWork unitOfWork)
    {
        _roles = roles;
        _usuarios = usuarios;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<Guid>> Handle(DesactivarRol comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.EjecutadoPor))
            return DomainError.Invalid("El usuario que ejecuta es obligatorio.");

        var rol = await _roles.ObtenerPorIdAsync(comando.RolId, ct);
        if (rol is null)
            return DomainError.NotFound("Rol", comando.RolId);

        var usuarios = await _usuarios.ObtenerTodosAsync(ct);
        if (usuarios.Any(u => u.RolId == rol.Id))
            return DomainError.BusinessRule(
                $"El rol '{rol.Nombre}' tiene usuarios asignados; reasígnelos antes de desactivarlo.");

        rol.Desactivar();
        rol.EstablecerModificadoPor(comando.EjecutadoPor.Trim());
        _roles.Actualizar(rol);
        await _unitOfWork.GuardarCambiosAsync(ct);
        return rol.Id;
    }
}
