using SICAFIN.Domain.Creditos;

namespace SICAFIN.Application.Creditos.Dtos;

public sealed record CuotaDto(
    int Numero,
    DateOnly Vencimiento,
    decimal Capital,
    decimal Interes,
    decimal Total,
    string Estado)
{
    public decimal CapitalPagado { get; init; }
    public decimal InteresPagado { get; init; }
    public decimal MoraPendiente { get; init; }
    public decimal CargosPendientes { get; init; }
    public decimal CapitalPendiente => Capital - CapitalPagado;
    public decimal InteresPendiente => Interes - InteresPagado;
    public decimal SaldoPendiente => CapitalPendiente + InteresPendiente + MoraPendiente + CargosPendientes;
    public bool EstaPendiente => Estado == nameof(EstadoCuota.Pendiente);
}

public sealed record GaranteDto(Guid ClienteId, string Nombres, string Cedula, decimal MontoGarantia)
{
    public Guid Id { get; init; }
    public int IndiceOriginal { get; init; } = -1;
    public string Estado { get; init; } = "Activo";
    public string Tipo { get; init; } = "Socio";
    public decimal MontoEjecutado { get; init; }
}

public sealed record GarantiaDto(string Descripcion, decimal ValorDeclarado);

public sealed record TransaccionDto(
    string Tipo,
    decimal Monto,
    decimal ACapital,
    decimal AInteres,
    decimal AMora,
    DateOnly Fecha,
    string UsuarioId,
    string? Referencia)
{
    public decimal ACargo { get; init; }
    public int Secuencia { get; init; }
}

public sealed record CreditoDto(
    Guid Id,
    string NumeroCredito,
    Guid ClienteId,
    Guid ProductoCreditoId,
    decimal MontoSolicitado,
    decimal MontoAprobado,
    decimal TasaAnual,
    int PlazoMeses,
    string Estado,
    DateOnly FechaSolicitud,
    DateOnly? FechaAprobacion,
    DateOnly? FechaDesembolso,
    decimal SaldoCapital,
    IReadOnlyList<CuotaDto> Cuotas,
    IReadOnlyList<GaranteDto> Garantes,
    IReadOnlyList<GarantiaDto> Garantias,
    IReadOnlyList<TransaccionDto> Transacciones)
{
    public Guid SucursalId { get; init; }
    public decimal? TotalAdeudado { get; init; }
    public decimal SaldoAFavor { get; init; }
    // Precondiciones de las transiciones de Credito (fuente: el agregado de dominio).
    public bool EstaActivo => Estado == nameof(EstadoCredito.Activo);
    public bool PuedeAprobarse => Estado == nameof(EstadoCredito.Solicitado);
    public bool PuedeDesembolsarse => Estado == nameof(EstadoCredito.Aprobado);
    public bool PuedeCobrarse => EstaActivo;
    public bool PuedeReestructurarse => EstaActivo;
    public TransaccionDto? UltimoPagoReversible { get; init; }
    public bool PuedeReversarUltimoPago => UltimoPagoReversible is not null;

    /// <summary>Primera cuota pendiente según el cronograma.</summary>
    public CuotaDto? ProximaCuota => Cuotas.Where(c => c.EstaPendiente).MinBy(c => c.Numero);
}
