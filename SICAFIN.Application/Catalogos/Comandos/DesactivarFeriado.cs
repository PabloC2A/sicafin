using SICAFIN.Application.Common;

namespace SICAFIN.Application.Catalogos.Comandos;

public sealed record DesactivarFeriado(Guid FeriadoId, string UsuarioId) : IComando<Guid>;
