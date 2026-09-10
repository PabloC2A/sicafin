namespace SICAFIN.Application.Creditos.Dtos;

public sealed record CuotaDto(
    int Numero,
    DateOnly Vencimiento,
    decimal Capital,
    decimal Interes,
    decimal Total,
    string Estado);

public sealed record GaranteDto(Guid ClienteId, string Nombres, string Cedula, decimal MontoGarantia);

public sealed record GarantiaDto(string Descripcion, decimal ValorDeclarado);

public sealed record TransaccionDto(
    string Tipo,
    decimal Monto,
    decimal ACapital,
    decimal AInteres,
    decimal AMora,
    DateOnly Fecha,
    string UsuarioId,
    string? Referencia);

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
    IReadOnlyList<TransaccionDto> Transacciones);
