using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Application.Seguridad.Consultas;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Application.Seguridad.Handlers;

internal sealed class ListarRolesAsignablesHandler(IRolRepositorio roles, IUsuarioActual actor)
    : IManejadorConsulta<ListarRolesAsignables, IReadOnlyList<RolAsignableDto>>
{
    public async Task<Resultado<IReadOnlyList<RolAsignableDto>>> Handle(ListarRolesAsignables consulta, CancellationToken ct)
    {
        var lista = await roles.ObtenerTodosAsync(ct);
        return lista.Where(rol => rol.Activo && PoliticaDelegacionRoles.Abarca(actor, rol))
            .Select(rol => new RolAsignableDto(rol.Id, rol.Nombre))
            .OrderBy(rol => rol.Nombre, StringComparer.OrdinalIgnoreCase)
            .ToList().AsReadOnly();
    }
}
