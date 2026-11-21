using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Application.Seguridad.Handlers;

internal sealed class DesactivarUsuarioHandler(
    IUsuarioRepositorio usuarios,
    IUnitOfWork unitOfWork,
    IRolRepositorio roles,
    IUsuarioActual actor,
    ITurnoCajaRepositorio turnos)
    : IManejadorComando<DesactivarUsuario, Guid>
{
    public async Task<Resultado<Guid>> Handle(DesactivarUsuario comando, CancellationToken ct)
    {
        var usuario = await usuarios.ObtenerPorIdAsync(comando.UsuarioId, ct);
        if (usuario is null)
            return DomainError.NotFound("Usuario", comando.UsuarioId);

        if (usuario.Codigo.Equals(comando.EjecutadoPor.Trim(), StringComparison.OrdinalIgnoreCase))
            return DomainError.BusinessRule("Un usuario no puede desactivarse a sí mismo.");

        if (!await PoliticaDelegacionRoles.AbarcaRolActualAsync(actor, usuario, roles, ct))
            return PoliticaDelegacionRoles.UsuarioFueraDeAlcance();
        if (await turnos.TieneTurnoAbiertoAsync(usuario.Codigo, ct))
            return DomainError.BusinessRule("El operador debe cerrar su turno de caja antes de desactivar su cuenta.");

        try
        {
            usuario.Desactivar();
            usuario.EstablecerModificadoPor(comando.EjecutadoPor.Trim());
            usuarios.Actualizar(usuario);
            await unitOfWork.GuardarCambiosAsync(ct);
            return usuario.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
