using SICAFIN.Application.Common;

namespace SICAFIN.Application.Ahorros.Comandos;

public sealed record AplicarCargoAhorro(Guid CuentaId, decimal Monto, string UsuarioId, string? Concepto = null)
    : IComando<Guid>;

public sealed record CapitalizarInteresConRetencion(Guid CuentaId, int Dias, string UsuarioId)
    : IComando<decimal>;
