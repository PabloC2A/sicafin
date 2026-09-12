using SICAFIN.Application.Common;
using SICAFIN.Application.Seguridad.Consultas;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Application.Seguridad.Handlers;

internal sealed class ListarUsuariosHandler(
    IUsuarioRepositorio usuarios,
    IRolRepositorio roles)
    : IManejadorConsulta<ListarUsuarios, IReadOnlyList<Dtos.UsuarioDto>>
{
    public async Task<Resultado<IReadOnlyList<Dtos.UsuarioDto>>> Handle(
        ListarUsuarios consulta, CancellationToken ct)
    {
        var listaUsuarios = await usuarios.ObtenerTodosAsync(ct);
        var listaRoles = await roles.ObtenerTodosAsync(ct);
        var nombres = listaRoles.ToDictionary(r => r.Id, r => r.Nombre);

        var dtos = listaUsuarios
            .Select(u => new Dtos.UsuarioDto(
                u.Id, u.Codigo, u.Nombres, u.RolId,
                nombres.GetValueOrDefault(u.RolId, "—"),
                u.Activo, u.Bloqueado, u.UltimoAcceso, u.CreadoEn))
            .ToList()
            .AsReadOnly();

        return dtos;
    }
}
