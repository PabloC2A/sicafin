using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Application.Seguridad.Handlers;

internal sealed class BloquearUsuarioHandler(
    IUsuarioRepositorio usuarios,
    IUnitOfWork unitOfWork,
    IRolRepositorio roles,
    IUsuarioActual actor)
    : IManejadorComando<BloquearUsuario, Guid>
{
    public async Task<Resultado<Guid>> Handle(BloquearUsuario comando, CancellationToken ct)
    {
        var usuario = await usuarios.ObtenerPorIdAsync(comando.UsuarioId, ct);
        if (usuario is null)
            return DomainError.NotFound("Usuario", comando.UsuarioId);

        if (usuario.Codigo.Equals(comando.EjecutadoPor.Trim(), StringComparison.OrdinalIgnoreCase))
            return DomainError.BusinessRule("Un usuario no puede bloquearse a sí mismo.");

        if (!await PoliticaDelegacionRoles.AbarcaRolActualAsync(actor, usuario, roles, ct))
            return PoliticaDelegacionRoles.UsuarioFueraDeAlcance();

        usuario.Bloquear(string.IsNullOrWhiteSpace(comando.Motivo) ? "Bloqueo manual" : comando.Motivo.Trim());
        usuario.EstablecerModificadoPor(comando.EjecutadoPor.Trim());
        usuarios.Actualizar(usuario);
        await unitOfWork.GuardarCambiosAsync(ct);
        return usuario.Id;
    }
}
