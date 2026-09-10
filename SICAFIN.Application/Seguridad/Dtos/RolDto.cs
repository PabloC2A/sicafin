namespace SICAFIN.Application.Seguridad.Dtos;

public sealed record RolDto(
    Guid Id,
    string Nombre,
    string? Descripcion,
    IReadOnlyList<string> Permisos,
    bool Activo);
