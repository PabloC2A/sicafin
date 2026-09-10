using SICAFIN.Application.Common;

namespace SICAFIN.Application.Productos.Comandos;

public sealed record DesactivarProductoCredito(Guid ProductoId, string UsuarioId, string? Motivo = null) : IComando<Guid>;
