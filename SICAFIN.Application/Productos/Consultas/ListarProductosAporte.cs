using SICAFIN.Application.Common;

namespace SICAFIN.Application.Productos.Consultas;

public sealed record ListarProductosAporte(bool SoloActivos = false) : IConsulta<IReadOnlyList<Dtos.ProductoAporteDto>>;
