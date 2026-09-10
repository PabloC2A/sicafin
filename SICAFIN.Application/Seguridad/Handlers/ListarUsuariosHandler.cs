using SICAFIN.Application.Common;
using SICAFIN.Application.Seguridad.Consultas;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Application.Seguridad.Handlers;

internal sealed class ListarUsuariosHandler
    : IManejadorConsulta<ListarUsuarios, IReadOnlyList<Dtos.UsuarioDto>>
{
    private readonly IUsuarioRepositorio _usuarios;
    private readonly IRolRepositorio _roles;

    public ListarUsuariosHandler(IUsuarioRepositorio usuarios, IRolRepositorio roles)
    {
        _usuarios = usuarios;
        _roles = roles;
    }

    public async Task<Resultado<IReadOnlyList<Dtos.UsuarioDto>>> Handle(
        ListarUsuarios consulta, CancellationToken ct)
    {
        var usuarios = await _usuarios.ObtenerTodosAsync(ct);
        var roles = await _roles.ObtenerTodosAsync(ct);
        var nombres = roles.ToDictionary(r => r.Id, r => r.Nombre);

        var dtos = usuarios
            .Select(u => new Dtos.UsuarioDto(
                u.Id, u.Codigo, u.Nombres, u.RolId,
                nombres.GetValueOrDefault(u.RolId, "—"),
                u.Activo, u.Bloqueado, u.UltimoAcceso, u.CreadoEn))
            .ToList()
            .AsReadOnly();

        return dtos;
    }
}
