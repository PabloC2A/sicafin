using SICAFIN.Application.Common;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Application.Seguridad.Handlers;

internal sealed class DesactivarUsuarioHandler(
    IUsuarioRepositorio usuarios,
    IUnitOfWork unitOfWork)
    : IManejadorComando<DesactivarUsuario, Guid>
{
    public async Task<Resultado<Guid>> Handle(DesactivarUsuario comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.EjecutadoPor))
            return DomainError.Invalid("El usuario que ejecuta es obligatorio.");

        var usuario = await usuarios.ObtenerPorIdAsync(comando.UsuarioId, ct);
        if (usuario is null)
            return DomainError.NotFound("Usuario", comando.UsuarioId);

        if (usuario.Codigo.Equals(comando.EjecutadoPor.Trim(), StringComparison.OrdinalIgnoreCase))
            return DomainError.BusinessRule("Un usuario no puede desactivarse a sí mismo.");

        usuario.Desactivar();
        usuario.EstablecerModificadoPor(comando.EjecutadoPor.Trim());
        usuarios.Actualizar(usuario);
        await unitOfWork.GuardarCambiosAsync(ct);
        return usuario.Id;
    }
}
