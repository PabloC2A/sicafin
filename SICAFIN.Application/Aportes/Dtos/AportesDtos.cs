using SICAFIN.Domain.Aportes;

namespace SICAFIN.Application.Aportes.Dtos;

public sealed record MovimientoAporteDto(
    string Tipo,
    int Certificados,
    decimal ValorNominal,
    decimal Total,
    DateTime Fecha,
    string UsuarioId,
    string? Referencia,
    string? Banco);

public sealed record CuentaAporteDto(
    Guid Id,
    string NumeroCuenta,
    Guid ClienteId,
    Guid ProductoAporteId,
    Guid SucursalId,
    decimal ValorNominal,
    int Certificados,
    decimal Total,
    string Estado,
    DateOnly FechaApertura,
    IReadOnlyList<MovimientoAporteDto> Movimientos)
{
    /// <summary>La cuenta admite compra de certificados y liquidación.</summary>
    public bool EstaActiva => Estado == nameof(EstadoCuentaAporte.Activa);
}
