using SICAFIN.Application.Common;
using SICAFIN.Application.Seguridad.Consultas;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Application.Seguridad.Handlers;

internal sealed class ListarRolesHandler
    : IManejadorConsulta<ListarRoles, IReadOnlyList<Dtos.RolDto>>
{
    private readonly IRolRepositorio _roles;

    public ListarRolesHandler(IRolRepositorio roles)
    {
        _roles = roles;
    }

    public async Task<Resultado<IReadOnlyList<Dtos.RolDto>>> Handle(
        ListarRoles consulta, CancellationToken ct)
    {
        var roles = await _roles.ObtenerTodosAsync(ct);
        var dtos = roles
            .Select(r => new Dtos.RolDto(r.Id, r.Nombre, r.Descripcion, [.. r.Permisos], r.Activo))
            .ToList()
            .AsReadOnly();

        return dtos;
    }
}
