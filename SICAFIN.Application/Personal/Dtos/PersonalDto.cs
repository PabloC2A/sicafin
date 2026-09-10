namespace SICAFIN.Application.Personal.Dtos;

public sealed record PersonalDto(
    Guid Id,
    string Nombres,
    string Apellidos,
    string NombreCompleto,
    string Cedula,
    string Celular,
    string? Email,
    Guid SucursalId,
    bool EsOficialCredito,
    string? Puesto,
    DateOnly? FechaIngreso,
    Guid? UsuarioId,
    bool Activo);
