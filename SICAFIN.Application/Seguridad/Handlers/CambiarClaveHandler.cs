using SICAFIN.Application.Common;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Application.Seguridad.Handlers;

internal sealed class CambiarClaveHandler(
    IUsuarioRepositorio usuarios,
    ICifradorClaves cifrador,
    IUnitOfWork unitOfWork)
    : IManejadorComando<CambiarClave, Guid>
{
    public async Task<Resultado<Guid>> Handle(CambiarClave comando, CancellationToken ct)
    {
        var usuario = await usuarios.ObtenerPorIdAsync(comando.UsuarioId, ct);
        if (usuario is null)
            return DomainError.NotFound("Usuario", comando.UsuarioId);

        if (!cifrador.Verificar(comando.ClaveActualPlana, usuario.HashClave, usuario.Salt))
            return DomainError.Invalid("La clave actual no es correcta.");

        try
        {
            var (hash, salt) = cifrador.CrearHash(comando.ClaveNuevaPlana);
            usuario.CambiarClave(hash, salt);
            usuario.EstablecerModificadoPor(usuario.Codigo);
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
