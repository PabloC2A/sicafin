using SICAFIN.Application.Common;
using SICAFIN.Application.Seguridad.Consultas;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Application.Seguridad.Handlers;

internal sealed class ListarRolesHandler(IRolRepositorio roles)
    : IManejadorConsulta<ListarRoles, IReadOnlyList<Dtos.RolDto>>
{
    public async Task<Resultado<IReadOnlyList<Dtos.RolDto>>> Handle(
        ListarRoles consulta, CancellationToken ct)
    {
        var listaRoles = await roles.ObtenerTodosAsync(ct);
        var dtos = listaRoles
            .Select(r => new Dtos.RolDto(r.Id, r.Nombre, r.Descripcion, [.. r.Permisos], r.Activo))
            .ToList()
            .AsReadOnly();

        return dtos;
    }
}
