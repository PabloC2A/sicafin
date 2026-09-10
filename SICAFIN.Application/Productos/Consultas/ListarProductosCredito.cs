using SICAFIN.Application.Common;

namespace SICAFIN.Application.Productos.Consultas;

public sealed record ListarProductosCredito(bool SoloActivos = false) : IConsulta<IReadOnlyList<Dtos.ProductoCreditoDto>>;
