using MediatR;
using SICAFIN.Application.Common;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Application.Seguridad.Handlers;

internal sealed class DesbloquearUsuarioHandler
    : IManejadorComando<DesbloquearUsuario, Guid>
{
    private readonly IUsuarioRepositorio _usuarios;
    private readonly IUnitOfWork _unitOfWork;

    public DesbloquearUsuarioHandler(IUsuarioRepositorio usuarios, IUnitOfWork unitOfWork)
    {
        _usuarios = usuarios;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<Guid>> Handle(DesbloquearUsuario comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.EjecutadoPor))
            return DomainError.Invalid("El usuario que ejecuta es obligatorio.");

        var usuario = await _usuarios.ObtenerPorIdAsync(comando.UsuarioId, ct);
        if (usuario is null)
            return DomainError.NotFound("Usuario", comando.UsuarioId);

        usuario.Desbloquear();
        usuario.EstablecerModificadoPor(comando.EjecutadoPor.Trim());
        _usuarios.Actualizar(usuario);
        await _unitOfWork.GuardarCambiosAsync(ct);
        return usuario.Id;
    }
}
