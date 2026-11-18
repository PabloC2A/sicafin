using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;

namespace SICAFIN.Application.Productos.Consultas;

[AccesoAutenticado]
public sealed record ListarProductosAporte(bool SoloActivos = false) : IConsulta<IReadOnlyList<Dtos.ProductoAporteDto>>;
