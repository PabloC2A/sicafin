using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;

namespace SICAFIN.Application.Productos.Consultas;

[AccesoAutenticado]
public sealed record ListarProductosCredito(bool SoloActivos = false) : IConsulta<IReadOnlyList<Dtos.ProductoCreditoDto>>;
