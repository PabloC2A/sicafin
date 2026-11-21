using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Application.Seguridad.Handlers;

internal sealed class AsignarRolHandler(
    IUsuarioRepositorio usuarios,
    IRolRepositorio roles,
    IUnitOfWork unitOfWork,
    IUsuarioActual actor,
    ITurnoCajaRepositorio turnos)
    : IManejadorComando<AsignarRol, Guid>
{
    public async Task<Resultado<Guid>> Handle(AsignarRol comando, CancellationToken ct)
    {
        var usuario = await usuarios.ObtenerPorIdAsync(comando.UsuarioId, ct);
        if (usuario is null)
            return DomainError.NotFound("Usuario", comando.UsuarioId);

        var rol = await roles.ObtenerPorIdAsync(comando.RolId, ct);
        if (rol is null)
            return DomainError.NotFound("Rol", comando.RolId);

        if (!rol.Activo)
            return DomainError.BusinessRule("El rol no está activo.");
        if (!PoliticaDelegacionRoles.Abarca(actor, rol))
            return DomainError.Forbidden("El rol seleccionado contiene permisos que usted no puede delegar.");
        if (usuario.RolId == rol.Id)
            return usuario.Id;
        if (string.Equals(usuario.Codigo, "admin", StringComparison.OrdinalIgnoreCase))
            return DomainError.Forbidden("El usuario administrador inicial debe conservar su rol.");

        if (!await PoliticaDelegacionRoles.AbarcaRolActualAsync(actor, usuario, roles, ct))
            return PoliticaDelegacionRoles.UsuarioFueraDeAlcance();
        if (!rol.TienePermiso(Permisos.AhorrosOperar) && await turnos.TieneTurnoAbiertoAsync(usuario.Codigo, ct))
            return DomainError.BusinessRule("El operador debe cerrar su turno de caja antes de cambiar a un rol sin permiso de operación.");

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
