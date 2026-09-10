using MediatR;
using SICAFIN.Application.Common;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Application.Seguridad.Handlers;

internal sealed class DesactivarUsuarioHandler
    : IManejadorComando<DesactivarUsuario, Guid>
{
    private readonly IUsuarioRepositorio _usuarios;
    private readonly IUnitOfWork _unitOfWork;

    public DesactivarUsuarioHandler(IUsuarioRepositorio usuarios, IUnitOfWork unitOfWork)
    {
        _usuarios = usuarios;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<Guid>> Handle(DesactivarUsuario comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.EjecutadoPor))
            return DomainError.Invalid("El usuario que ejecuta es obligatorio.");

        var usuario = await _usuarios.ObtenerPorIdAsync(comando.UsuarioId, ct);
        if (usuario is null)
            return DomainError.NotFound("Usuario", comando.UsuarioId);

        if (usuario.Codigo.Equals(comando.EjecutadoPor.Trim(), StringComparison.OrdinalIgnoreCase))
            return DomainError.BusinessRule("Un usuario no puede desactivarse a sí mismo.");

        usuario.Desactivar();
        usuario.EstablecerModificadoPor(comando.EjecutadoPor.Trim());
        _usuarios.Actualizar(usuario);
        await _unitOfWork.GuardarCambiosAsync(ct);
        return usuario.Id;
    }
}
