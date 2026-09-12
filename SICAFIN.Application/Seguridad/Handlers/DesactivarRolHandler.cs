using SICAFIN.Application.Common;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Application.Seguridad.Handlers;

internal sealed class DesactivarRolHandler(
    IRolRepositorio roles,
    IUsuarioRepositorio usuarios,
    IUnitOfWork unitOfWork)
    : IManejadorComando<DesactivarRol, Guid>
{
    public async Task<Resultado<Guid>> Handle(DesactivarRol comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.EjecutadoPor))
            return DomainError.Invalid("El usuario que ejecuta es obligatorio.");

        var rol = await roles.ObtenerPorIdAsync(comando.RolId, ct);
        if (rol is null)
            return DomainError.NotFound("Rol", comando.RolId);

        var todosUsuarios = await usuarios.ObtenerTodosAsync(ct);
        if (todosUsuarios.Any(u => u.RolId == rol.Id))
            return DomainError.BusinessRule(
                $"El rol '{rol.Nombre}' tiene usuarios asignados; reasígnelos antes de desactivarlo.");

        rol.Desactivar();
        rol.EstablecerModificadoPor(comando.EjecutadoPor.Trim());
        roles.Actualizar(rol);
        await unitOfWork.GuardarCambiosAsync(ct);
        return rol.Id;
    }
}
