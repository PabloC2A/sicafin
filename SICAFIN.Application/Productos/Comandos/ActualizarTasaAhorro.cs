using SICAFIN.Application.Common;

namespace SICAFIN.Application.Productos.Comandos;

public sealed record ActualizarTasaAhorro(Guid ProductoId, decimal NuevaTasa, string UsuarioId) : IComando<Guid>;
