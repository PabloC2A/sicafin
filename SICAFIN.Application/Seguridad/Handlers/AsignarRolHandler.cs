using MediatR;
using SICAFIN.Application.Common;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Application.Seguridad.Handlers;

internal sealed class AsignarRolHandler
    : IManejadorComando<AsignarRol, Guid>
{
    private readonly IUsuarioRepositorio _usuarios;
    private readonly IRolRepositorio _roles;
    private readonly IUnitOfWork _unitOfWork;

    public AsignarRolHandler(
        IUsuarioRepositorio usuarios,
        IRolRepositorio roles,
        IUnitOfWork unitOfWork)
    {
        _usuarios = usuarios;
        _roles = roles;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<Guid>> Handle(AsignarRol comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.EjecutadoPor))
            return DomainError.Invalid("El usuario que ejecuta es obligatorio.");

        var usuario = await _usuarios.ObtenerPorIdAsync(comando.UsuarioId, ct);
        if (usuario is null)
            return DomainError.NotFound("Usuario", comando.UsuarioId);

        var rol = await _roles.ObtenerPorIdAsync(comando.RolId, ct);
        if (rol is null)
            return DomainError.NotFound("Rol", comando.RolId);

        if (!rol.Activo)
            return DomainError.BusinessRule("El rol no está activo.");

        try
        {
            usuario.AsignarRol(rol.Id);
            usuario.EstablecerModificadoPor(comando.EjecutadoPor.Trim());
            _usuarios.Actualizar(usuario);
            await _unitOfWork.GuardarCambiosAsync(ct);
            return usuario.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.Invalid(ex.Message);
        }
    }
}
