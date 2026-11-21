namespace SICAFIN.Application.Seguridad.Dtos;

public sealed record UsuarioDto(
    Guid Id,
    string Codigo,
    string Nombres,
    Guid RolId,
    string Rol,
    bool Activo,
    bool Bloqueado,
    DateTime? UltimoAcceso,
    DateTime CreadoEn)
{
    public bool PuedeAdministrar { get; init; }
}
