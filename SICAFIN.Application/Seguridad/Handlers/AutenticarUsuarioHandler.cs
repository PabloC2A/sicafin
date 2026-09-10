using MediatR;
using SICAFIN.Application.Common;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Application.Seguridad.Handlers;

internal sealed class AutenticarUsuarioHandler
    : IManejadorComando<AutenticarUsuario, SesionDto>
{
    private readonly IUsuarioRepositorio _usuarios;
    private readonly IRolRepositorio _roles;
    private readonly ICifradorClaves _cifrador;
    private readonly IUnitOfWork _unitOfWork;

    public AutenticarUsuarioHandler(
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

    public async Task<Resultado<SesionDto>> Handle(AutenticarUsuario comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.Codigo) || string.IsNullOrWhiteSpace(comando.ClavePlana))
            return DomainError.Invalid("Código y clave son obligatorios.");

        var usuario = await _usuarios.ObtenerPorCodigoAsync(comando.Codigo.Trim().ToLowerInvariant(), ct);

        // Respuesta genérica para no revelar si el código existe.
        if (usuario is null || !usuario.PuedeAcceder)
            return DomainError.Invalid("Credenciales inválidas.");

        if (!_cifrador.Verificar(comando.ClavePlana, usuario.HashClave, usuario.Salt))
        {
            usuario.RegistrarFalloAcceso();
            usuario.EstablecerModificadoPor(usuario.Codigo);
            _usuarios.Actualizar(usuario);
            await _unitOfWork.GuardarCambiosAsync(ct);
            return DomainError.Invalid("Credenciales inválidas.");
        }

        var rol = await _roles.ObtenerPorIdAsync(usuario.RolId, ct);
        if (rol is null || !rol.Activo)
            return DomainError.BusinessRule("El rol del usuario no está disponible.");

        usuario.RegistrarAccesoExitoso();
        usuario.EstablecerModificadoPor(usuario.Codigo);
        _usuarios.Actualizar(usuario);
        await _unitOfWork.GuardarCambiosAsync(ct);

        return new SesionDto(
            usuario.Id,
            usuario.Codigo,
            usuario.Nombres,
            rol.Id,
            rol.Nombre,
            [.. rol.Permisos],
            DateTime.UtcNow);
    }
}
