using SICAFIN.Application.Common;
using SICAFIN.Application.Creditos.Dtos;

namespace SICAFIN.Application.Creditos.Consultas;

public sealed record ObtenerCredito(Guid CreditoId) : IConsulta<CreditoDto>;

public sealed record FilaCarteraDto(
    Guid CreditoId,
    string NumeroCredito,
    Guid ClienteId,
    decimal SaldoCapital,
    int DiasMora,
    string Rango,
    decimal TotalAdeudado,
    string Titular = "Titular no disponible");

public sealed record ListarCarteraVencida(DateOnly? AlCorte = null) : IConsulta<IReadOnlyList<FilaCarteraDto>>;
