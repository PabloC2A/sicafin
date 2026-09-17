namespace SICAFIN.Application.Ahorros.Dtos;

public sealed record MovimientoAhorroDto(
    string Tipo,
    decimal Monto,
    DateTime Fecha,
    string UsuarioId,
    Guid? TurnoId,
    Guid? MedioPagoId,
    string? Referencia,
    string? Banco,
    string? Descripcion);

public sealed record CuentaAhorroDto(
    Guid Id,
    string NumeroCuenta,
    Guid ClienteId,
    Guid ProductoAhorroId,
    Guid SucursalId,
    decimal TasaPactada,
    decimal Saldo,
    string Estado,
    DateOnly FechaApertura,
    DateOnly FechaUltimoInteres,
    int? PlazoDias,
    DateOnly? FechaVencimiento,
    IReadOnlyList<MovimientoAhorroDto> Movimientos);
