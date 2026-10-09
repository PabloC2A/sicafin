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

/// <summary>Cuenta de un rol contable del producto. <see cref="MedioPagoId"/> null = cuenta por defecto del rol.</summary>
public sealed record MapeoRolProductoDto(
    Guid Id,
    Guid ProductoId,
    string Rol,
    Guid? MedioPagoId,
    string CuentaCodigo);

public sealed record MapeoActividadFinancieraDto(
    Guid Id,
    string Actividad,
    string CuentaCodigo);
