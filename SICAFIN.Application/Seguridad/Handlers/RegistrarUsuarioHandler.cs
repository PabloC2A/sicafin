using MediatR;
using SICAFIN.Application.Common;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Application.Seguridad.Handlers;

internal sealed class RegistrarUsuarioHandler
    : IManejadorComando<RegistrarUsuario, Guid>
{
    private readonly IUsuarioRepositorio _usuarios;
    private readonly IRolRepositorio _roles;
    private readonly ICifradorClaves _cifrador;
    private readonly IUnitOfWork _unitOfWork;

    public RegistrarUsuarioHandler(
        IUsuarioRepositorio usuarios,
        IRolRepositorio roles,
        ICifradorClaves cifrador,
        IUnitOfWork unitOfWork)
    {
        _usuarios = usuarios;
        _roles = roles;
        _cifrador = cifrador;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<Guid>> Handle(RegistrarUsuario comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.ClavePlana) || comando.ClavePlana.Length < 6)
            return DomainError.Invalid("La clave debe tener al menos 6 caracteres.");

        var rol = await _roles.ObtenerPorIdAsync(comando.RolId, ct);
        if (rol is null)
            return DomainError.NotFound("Rol", comando.RolId);

        if (!rol.Activo)
            return DomainError.BusinessRule("El rol no está activo.");

        var existente = await _usuarios.ObtenerPorCodigoAsync(comando.Codigo.Trim().ToLowerInvariant(), ct);
        if (existente is not null)
            return DomainError.Conflict($"Ya existe un usuario con el código '{comando.Codigo}'.");

        try
        {
            if (string.IsNullOrWhiteSpace(comando.UsuarioId))
                return DomainError.Invalid("El usuario que registra es obligatorio.");

            var (hash, salt) = _cifrador.CrearHash(comando.ClavePlana);
            var usuario = Usuario.Crear(comando.Codigo, comando.Nombres, hash, salt, rol.Id);
            usuario.EstablecerCreadoPor(comando.UsuarioId.Trim());

            await _usuarios.AgregarAsync(usuario, ct);
            await _unitOfWork.GuardarCambiosAsync(ct);

            return usuario.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.Invalid(ex.Message);
        }
    }
}
