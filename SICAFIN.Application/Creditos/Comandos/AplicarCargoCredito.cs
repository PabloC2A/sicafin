using SICAFIN.Application.Common;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Application.Creditos.Comandos;

public sealed record AplicarCargoCredito(
    Guid CreditoId,
    Guid CargoId,
    string Nombre,
    TipoCargoCredito Tipo,
    MomentoCargoCredito Momento,
    decimal Monto,
    string UsuarioId,
    int? CuotaNumero = null) : IComando<int>;
