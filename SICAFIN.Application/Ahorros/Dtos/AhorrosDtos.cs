using SICAFIN.Domain.Ahorros;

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
    IReadOnlyList<MovimientoAhorroDto> Movimientos,
    bool RetieneImpuesto = false,
    Guid? GrupoImpuestoId = null)
{
    /// <summary>La libreta admite depósitos, retiros y mantenimiento.</summary>
    public bool EstaActiva => Estado == nameof(EstadoCuentaAhorro.Activa);

    /// <summary>El DPF está activo y vencido a la fecha operativa indicada.</summary>
    public bool PuedeLiquidarseEl(DateOnly fecha) => EstaActiva && FechaVencimiento <= fecha;
}
