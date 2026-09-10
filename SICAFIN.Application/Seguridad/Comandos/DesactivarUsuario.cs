using SICAFIN.Application.Common;

namespace SICAFIN.Application.Seguridad.Comandos;

public sealed record DesactivarUsuario(Guid UsuarioId, string EjecutadoPor) : IComando<Guid>;
