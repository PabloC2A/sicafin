using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Application.Clientes.Dtos;

namespace SICAFIN.Application.Clientes.Consultas;

[AccesoAutenticado]
public sealed record ListarSucursales : IConsulta<IReadOnlyList<SucursalDto>>;
