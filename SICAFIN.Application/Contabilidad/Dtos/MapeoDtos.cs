namespace SICAFIN.Application.Contabilidad.Dtos;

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

/// <summary>Cuenta de un rol contable del producto de crédito. <see cref="MedioPagoId"/> null = cuenta por defecto del rol.</summary>
public sealed record MapeoRolCreditoDto(
    Guid Id,
    Guid ProductoCreditoId,
    string Rol,
    Guid? MedioPagoId,
    string CuentaCodigo);

/// <summary>Cuenta de un rol contable del producto de aporte. <see cref="MedioPagoId"/> null = cuenta por defecto del rol.</summary>
public sealed record MapeoRolAporteDto(
    Guid Id,
    Guid ProductoAporteId,
    string Rol,
    Guid? MedioPagoId,
    string CuentaCodigo);

public sealed record MapeoActividadFinancieraDto(
    Guid Id,
    string Actividad,
    string CuentaCodigo);
