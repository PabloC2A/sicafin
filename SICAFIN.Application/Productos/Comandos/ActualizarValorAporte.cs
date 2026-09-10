using SICAFIN.Application.Common;

namespace SICAFIN.Application.Productos.Comandos;

public sealed record ActualizarValorAporte(Guid ProductoId, decimal NuevoValor, string UsuarioId) : IComando<Guid>;
