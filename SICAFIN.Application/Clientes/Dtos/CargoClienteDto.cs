using SICAFIN.Domain.Clientes;

namespace SICAFIN.Application.Clientes.Dtos;

public sealed record AbonoCargoDto(
    string Tipo,
    decimal Monto,
    DateTime Fecha,
    Guid MedioPagoId,
    Guid? TurnoId,
    string UsuarioId,
    string? Motivo,
    string? Referencia,
    string? Banco);

public sealed record CargoClienteDto(
    Guid Id,
    Guid ClienteId,
    Guid CargoId,
    string Nombre,
    decimal Monto,
    bool EsMulta,
    DateOnly? FechaVencimiento,
    decimal MontoPagado,
    decimal MontoExonerado,
    decimal SaldoPendiente,
    string Estado,
    IReadOnlyList<AbonoCargoDto> Abonos)
{
    public bool EstaPendiente => Estado == nameof(EstadoCargoCliente.Pendiente);

    /// <summary>Admite cobro o exoneración: pendiente y con saldo.</summary>
    public bool AdmiteAbonos => EstaPendiente && SaldoPendiente > 0;
}
