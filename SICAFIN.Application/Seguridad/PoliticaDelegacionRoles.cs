using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Application.Seguridad;

internal static class PoliticaDelegacionRoles
{
    public static bool Abarca(IUsuarioActual actor, Rol rol) => actor.Autenticado && rol.Permisos.All(actor.Tiene);

    public static async Task<bool> AbarcaRolActualAsync(
        IUsuarioActual actor, Usuario usuario, IRolRepositorio roles, CancellationToken ct) =>
        await roles.ObtenerPorIdAsync(usuario.RolId, ct) is { } rol && Abarca(actor, rol);

    public static DomainError UsuarioFueraDeAlcance() =>
        DomainError.Forbidden("El rol actual del usuario queda fuera de su alcance de administración.");
}
