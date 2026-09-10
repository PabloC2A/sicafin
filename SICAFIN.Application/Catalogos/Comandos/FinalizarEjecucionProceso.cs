using SICAFIN.Application.Common;

namespace SICAFIN.Application.Catalogos.Comandos;

public sealed record FinalizarEjecucionProceso(Guid EjecucionId, bool Ok, string? Error, string UsuarioId) : IComando<Guid>;
