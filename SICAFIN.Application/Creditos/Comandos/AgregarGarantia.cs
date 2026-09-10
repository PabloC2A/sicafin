using SICAFIN.Application.Common;

namespace SICAFIN.Application.Creditos.Comandos;

public sealed record AgregarGarantia(
    Guid CreditoId,
    string Descripcion,
    decimal ValorDeclarado,
    string UsuarioId) : IComando<Guid>;
