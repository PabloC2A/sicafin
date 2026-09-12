using SICAFIN.Application.Common;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Application.Seguridad.Handlers;

internal sealed class AsignarRolHandler(
    IUsuarioRepositorio usuarios,
    IRolRepositorio roles,
    IUnitOfWork unitOfWork)
    : IManejadorComando<AsignarRol, Guid>
{
    public async Task<Resultado<Guid>> Handle(AsignarRol comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.EjecutadoPor))
            return DomainError.Invalid("El usuario que ejecuta es obligatorio.");

        var usuario = await usuarios.ObtenerPorIdAsync(comando.UsuarioId, ct);
        if (usuario is null)
            return DomainError.NotFound("Usuario", comando.UsuarioId);

        var rol = await roles.ObtenerPorIdAsync(comando.RolId, ct);
        if (rol is null)
            return DomainError.NotFound("Rol", comando.RolId);

        if (!rol.Activo)
            return DomainError.BusinessRule("El rol no está activo.");

        try
        {
            usuario.AsignarRol(rol.Id);
            usuario.EstablecerModificadoPor(comando.EjecutadoPor.Trim());
            usuarios.Actualizar(usuario);
            await unitOfWork.GuardarCambiosAsync(ct);
            return usuario.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.Invalid(ex.Message);
        }
    }
}
