namespace SICAFIN.Application.Contabilidad.Dtos;

public sealed record LineaDiarioDto(
    DateOnly Fecha,
    int Numero,
    string Tipo,
    string Detalle,
    string CuentaCodigo,
    string CuentaNombre,
    decimal Debe,
    decimal Haber,
    Guid? AsientoId = null);
