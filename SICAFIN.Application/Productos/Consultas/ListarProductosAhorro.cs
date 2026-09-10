using SICAFIN.Application.Common;

namespace SICAFIN.Application.Productos.Consultas;

public sealed record ListarProductosAhorro(bool SoloActivos = false) : IConsulta<IReadOnlyList<Dtos.ProductoAhorroDto>>;
