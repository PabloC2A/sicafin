using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Application.Seguridad.Handlers;

internal sealed class CambiarClaveHandler(
    IUsuarioRepositorio usuarios,
    ICifradorClaves cifrador,
    IUnitOfWork unitOfWork,
    IUsuarioActual usuarioActual)
    : IManejadorComando<CambiarClave, Guid>
{
    public async Task<Resultado<Guid>> Handle(CambiarClave comando, CancellationToken ct)
    {
        if (!usuarioActual.Autenticado)
            return DomainError.Forbidden("Debe iniciar sesión para cambiar su contraseña.");

        var usuario = await usuarios.ObtenerPorIdAsync(comando.UsuarioId, ct);
        if (usuario is null)
            return DomainError.NotFound("Usuario", comando.UsuarioId);

        if (!string.Equals(usuarioActual.Codigo, usuario.Codigo, StringComparison.OrdinalIgnoreCase)
            && !usuarioActual.Tiene(Permisos.AdminUsuarios))
            return DomainError.Forbidden("No puede cambiar la contraseña de otro usuario.");

        if (!cifrador.Verificar(comando.ClaveActualPlana, usuario.HashClave, usuario.Salt))
            return DomainError.Invalid("La clave actual no es correcta.");

        try
        {
            var (hash, salt) = cifrador.CrearHash(comando.ClaveNuevaPlana);
            usuario.CambiarClave(hash, salt);
            usuario.EstablecerModificadoPor(usuarioActual.Codigo);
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
