using SICAFIN.Application.Common;

namespace SICAFIN.Application.Seguridad.Comandos;

public sealed record BloquearUsuario(Guid UsuarioId, string EjecutadoPor, string Motivo = "Bloqueo manual") : IComando<Guid>;
