using SICAFIN.Application.Common;

namespace SICAFIN.Application.Creditos.Comandos;

public sealed record AgregarGarante(
    Guid CreditoId,
    Guid ClienteGaranteId,
    decimal MontoGarantia,
    string UsuarioId) : IComando<Guid>;
