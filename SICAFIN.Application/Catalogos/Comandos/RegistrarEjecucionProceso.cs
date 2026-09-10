using SICAFIN.Application.Common;

namespace SICAFIN.Application.Catalogos.Comandos;

public sealed record RegistrarEjecucionProceso(Guid ProcesoId, string? Parametros, string UsuarioId) : IComando<Guid>;
