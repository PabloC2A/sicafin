namespace SICAFIN.Application.Contabilidad.Dtos;

public sealed record CuentaDto(
    Guid Id,
    string Codigo,
    string Nombre,
    string Tipo,
    int Nivel,
    bool Posteable,
    string? Descripcion,
    bool Activa,
    bool PermiteAsientoManual = true);
