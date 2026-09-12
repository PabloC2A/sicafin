using SICAFIN.Application.Common;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Application.Seguridad.Handlers;

internal sealed class RegistrarUsuarioHandler(
    IUsuarioRepositorio usuarios,
    IRolRepositorio roles,
    ICifradorClaves cifrador,
    IUnitOfWork unitOfWork)
    : IManejadorComando<RegistrarUsuario, Guid>
{
    public async Task<Resultado<Guid>> Handle(RegistrarUsuario comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.ClavePlana) || comando.ClavePlana.Length < 6)
            return DomainError.Invalid("La clave debe tener al menos 6 caracteres.");

        var rol = await roles.ObtenerPorIdAsync(comando.RolId, ct);
        if (rol is null)
            return DomainError.NotFound("Rol", comando.RolId);

        if (!rol.Activo)
            return DomainError.BusinessRule("El rol no está activo.");

        var existente = await usuarios.ObtenerPorCodigoAsync(comando.Codigo.Trim().ToLowerInvariant(), ct);
        if (existente is not null)
            return DomainError.Conflict($"Ya existe un usuario con el código '{comando.Codigo}'.");

        try
        {
            if (string.IsNullOrWhiteSpace(comando.UsuarioId))
                return DomainError.Invalid("El usuario que registra es obligatorio.");

            var (hash, salt) = cifrador.CrearHash(comando.ClavePlana);
            var usuario = Usuario.Crear(comando.Codigo, comando.Nombres, hash, salt, rol.Id);
            usuario.EstablecerCreadoPor(comando.UsuarioId.Trim());

            await usuarios.AgregarAsync(usuario, ct);
            await unitOfWork.GuardarCambiosAsync(ct);

            return usuario.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.Invalid(ex.Message);
        }
    }
}
