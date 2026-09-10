using SICAFIN.Application.Common;

namespace SICAFIN.Application.Seguridad.Comandos;

public sealed record AsignarRol(Guid UsuarioId, Guid RolId, string EjecutadoPor) : IComando<Guid>;
