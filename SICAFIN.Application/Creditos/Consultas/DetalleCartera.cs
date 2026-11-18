using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Application.Creditos.Dtos;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Application.Creditos.Consultas;

[RequierePermiso(Permisos.CreditosConsultar)]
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

[RequierePermiso(Permisos.CreditosConsultar)]
public sealed record ListarCarteraVencida(DateOnly? AlCorte = null) : IConsulta<IReadOnlyList<FilaCarteraDto>>;
