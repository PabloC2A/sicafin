using SICAFIN.Application.Common;

namespace SICAFIN.Application.Seguridad.Comandos;

public sealed record DesbloquearUsuario(Guid UsuarioId, string EjecutadoPor) : IComando<Guid>;
