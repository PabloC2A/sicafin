namespace SICAFIN.Application.Contabilidad.Dtos;

public sealed record MapeoContableDto(
    Guid Id,
    Guid ProductoId,
    string Operacion,
    string CuentaDebeCodigo,
    string CuentaHaberCodigo,
    string? Descripcion);

public sealed record MapeoMedioPagoDto(
    Guid Id,
    Guid MedioPagoId,
    string NombreMedio,
    string CuentaCodigo);
