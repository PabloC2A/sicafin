using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Application.Seguridad.Handlers;

internal sealed class DesbloquearUsuarioHandler(
    IUsuarioRepositorio usuarios,
    IUnitOfWork unitOfWork,
    IRolRepositorio roles,
    IUsuarioActual actor)
    : IManejadorComando<DesbloquearUsuario, Guid>
{
    public async Task<Resultado<Guid>> Handle(DesbloquearUsuario comando, CancellationToken ct)
    {
        var usuario = await usuarios.ObtenerPorIdAsync(comando.UsuarioId, ct);
        if (usuario is null)
            return DomainError.NotFound("Usuario", comando.UsuarioId);

        if (!await PoliticaDelegacionRoles.AbarcaRolActualAsync(actor, usuario, roles, ct))
            return PoliticaDelegacionRoles.UsuarioFueraDeAlcance();

        usuario.Desbloquear();
        usuario.EstablecerModificadoPor(comando.EjecutadoPor.Trim());
        usuarios.Actualizar(usuario);
        await unitOfWork.GuardarCambiosAsync(ct);
        return usuario.Id;
    }
}
