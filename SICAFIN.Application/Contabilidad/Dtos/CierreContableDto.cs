namespace SICAFIN.Application.Contabilidad.Dtos;

/// <summary>Cierre contable de una agencia: bloquea toda operación con fecha valor menor o igual a <see cref="FechaCierre"/>.</summary>
public sealed record CierreContableDto(
    Guid Id,
    Guid SucursalId,
    DateOnly FechaCierre,
    string CerradoPor,
    string? Comentario);
