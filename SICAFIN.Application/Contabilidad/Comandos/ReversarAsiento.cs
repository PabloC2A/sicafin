using SICAFIN.Application.Common;

namespace SICAFIN.Application.Contabilidad.Comandos;

public sealed record ReversarAsiento(
    Guid AsientoId,
    string Motivo,
    string UsuarioId
) : IComando<int>;
