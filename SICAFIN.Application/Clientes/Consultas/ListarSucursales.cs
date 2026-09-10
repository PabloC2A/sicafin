using SICAFIN.Application.Common;
using SICAFIN.Application.Clientes.Dtos;

namespace SICAFIN.Application.Clientes.Consultas;

public sealed record ListarSucursales : IConsulta<IReadOnlyList<SucursalDto>>;
