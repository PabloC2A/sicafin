using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Application.Seguridad.Consultas;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Application.Seguridad.Handlers;

internal sealed class ListarUsuariosHandler(
    IUsuarioRepositorio usuarios,
    IRolRepositorio roles,
    IUsuarioActual actor)
    : IManejadorConsulta<ListarUsuarios, IReadOnlyList<Dtos.UsuarioDto>>
{
    public async Task<Resultado<IReadOnlyList<Dtos.UsuarioDto>>> Handle(
        ListarUsuarios consulta, CancellationToken ct)
    {
        var listaUsuarios = await usuarios.ObtenerTodosAsync(ct);
        var listaRoles = await roles.ObtenerTodosAsync(ct);
        var rolesPorId = listaRoles.ToDictionary(r => r.Id);

        var dtos = listaUsuarios
            .Select(u =>
            {
                var rol = rolesPorId.GetValueOrDefault(u.RolId);
                return new Dtos.UsuarioDto(u.Id, u.Codigo, u.Nombres, u.RolId, rol?.Nombre ?? "—",
                    u.Activo, u.Bloqueado, u.UltimoAcceso, u.CreadoEn)
                {
                    PuedeAdministrar = rol is not null && PoliticaDelegacionRoles.Abarca(actor, rol)
                };
            })
            .ToList()
            .AsReadOnly();

        return dtos;
    }
}
