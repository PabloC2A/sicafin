using SICAFIN.Application.Common;

namespace SICAFIN.Application.Catalogos.Comandos;

public sealed record MapearProductoCanasta(Guid ProductoCreditoId, Guid CanastaId, string UsuarioId) : IComando<Guid>;
