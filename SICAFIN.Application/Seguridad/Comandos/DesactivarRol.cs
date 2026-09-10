using SICAFIN.Application.Common;

namespace SICAFIN.Application.Seguridad.Comandos;

public sealed record DesactivarRol(Guid RolId, string EjecutadoPor) : IComando<Guid>;
