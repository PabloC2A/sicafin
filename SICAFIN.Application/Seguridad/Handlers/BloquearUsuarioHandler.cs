using MediatR;
using SICAFIN.Application.Common;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Application.Seguridad.Handlers;

internal sealed class BloquearUsuarioHandler
    : IManejadorComando<BloquearUsuario, Guid>
{
    private readonly IUsuarioRepositorio _usuarios;
    private readonly IUnitOfWork _unitOfWork;

    public BloquearUsuarioHandler(IUsuarioRepositorio usuarios, IUnitOfWork unitOfWork)
    {
        _usuarios = usuarios;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<Guid>> Handle(BloquearUsuario comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.EjecutadoPor))
            return DomainError.Invalid("El usuario que ejecuta es obligatorio.");

        var usuario = await _usuarios.ObtenerPorIdAsync(comando.UsuarioId, ct);
        if (usuario is null)
            return DomainError.NotFound("Usuario", comando.UsuarioId);

        usuario.Bloquear(string.IsNullOrWhiteSpace(comando.Motivo) ? "Bloqueo manual" : comando.Motivo.Trim());
        usuario.EstablecerModificadoPor(comando.EjecutadoPor.Trim());
        _usuarios.Actualizar(usuario);
        await _unitOfWork.GuardarCambiosAsync(ct);
        return usuario.Id;
    }
}
