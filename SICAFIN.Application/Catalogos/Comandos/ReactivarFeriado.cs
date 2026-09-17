using SICAFIN.Application.Common;

namespace SICAFIN.Application.Catalogos.Comandos;

public sealed record ReactivarFeriado(Guid FeriadoId, string UsuarioId) : IComando<Guid>;
