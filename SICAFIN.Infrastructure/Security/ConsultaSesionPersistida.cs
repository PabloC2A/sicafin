using Microsoft.EntityFrameworkCore;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Infrastructure.Security;

internal sealed class ConsultaSesionPersistida(SicafinDbContext db) : IConsultaSesionPersistida
{
    public async Task<bool> CoincideAsync(SesionDto sesion, CancellationToken ct)
    {
        var cuenta = await (from usuario in db.Usuarios.AsNoTracking()
                            join rol in db.Roles.AsNoTracking() on usuario.RolId equals rol.Id
                            where usuario.Id == sesion.UsuarioId && usuario.Codigo == sesion.Codigo
                                  && usuario.RolId == sesion.RolId && usuario.RevisionSeguridad == sesion.RevisionSeguridad
                                  && usuario.Activo && !usuario.Bloqueado && rol.Activo
                            select rol).SingleOrDefaultAsync(ct);

        return cuenta is not null && sesion.Permisos.All(cuenta.TienePermiso);
    }
}
