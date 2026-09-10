namespace SICAFIN.Application.Contabilidad.Dtos;

public sealed record PartidaDto(
    string CuentaCodigo,
    decimal Debe,
    decimal Haber,
    string? Descripcion = null);
