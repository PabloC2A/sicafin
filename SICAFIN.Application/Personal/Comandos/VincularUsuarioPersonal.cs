using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Personal;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Application.Personal.Comandos;

[RequierePermiso(Permisos.AdminUsuarios)]
public sealed record VincularUsuarioPersonal(Guid PersonalId, Guid UsuarioVinculadoId, string UsuarioId) : IComando<Guid>;

internal sealed class VincularUsuarioPersonalHandler(IPersonalRepositorio personal, IUsuarioRepositorio usuarios, IUnitOfWork uow)
    : IManejadorComando<VincularUsuarioPersonal, Guid>
{
    public async Task<Resultado<Guid>> Handle(VincularUsuarioPersonal comando, CancellationToken ct)
    {
        var empleado = await personal.ObtenerPorIdAsync(comando.PersonalId, ct);
        if (empleado is null) return DomainError.NotFound("Personal", comando.PersonalId);
        var usuario = await usuarios.ObtenerPorIdAsync(comando.UsuarioVinculadoId, ct);
        if (usuario is null) return DomainError.NotFound("Usuario", comando.UsuarioVinculadoId);
        if (!empleado.Activo || !usuario.Activo) return DomainError.BusinessRule("El personal y el usuario deben estar activos.");
        var asignado = (await personal.ListarAsync(ct: ct)).Any(p => p.Id != empleado.Id && p.UsuarioId == usuario.Id);
        if (asignado) return DomainError.Conflict("El usuario ya está vinculado a otro empleado.");
        if (empleado.UsuarioId == usuario.Id) return empleado.Id;
        if (empleado.UsuarioId.HasValue) return DomainError.Conflict("El empleado ya tiene un usuario vinculado.");
        empleado.EnlazarUsuario(usuario.Id); empleado.EstablecerModificadoPor(comando.UsuarioId);
        personal.Actualizar(empleado); await uow.GuardarCambiosAsync(ct);
        return empleado.Id;
    }
}
