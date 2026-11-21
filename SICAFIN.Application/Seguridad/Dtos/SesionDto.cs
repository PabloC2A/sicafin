namespace SICAFIN.Application.Seguridad.Dtos;

/// <summary>
/// Sesión autenticada para la app desktop (memoria, no token: una sola
/// instancia, una sola BD). La UI la conserva y envía Codigo como UsuarioId.
/// </summary>
public sealed record SesionDto(
    Guid UsuarioId,
    string Codigo,
    string Nombres,
    Guid RolId,
    string Rol,
    IReadOnlyList<string> Permisos,
    DateTime AutenticadoEn)
{
    public Guid RevisionSeguridad { get; init; }
}
