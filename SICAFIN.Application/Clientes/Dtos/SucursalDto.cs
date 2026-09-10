namespace SICAFIN.Application.Clientes.Dtos;

public sealed record SucursalDto(
    Guid Id,
    string Nombre,
    string Codigo,
    string? Calle,
    string? Ciudad,
    string? Provincia,
    bool Activa,
    Guid? PadreId,
    bool EsMatriz);
