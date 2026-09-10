using SICAFIN.Application.Common;
using SICAFIN.Application.Ahorros.Dtos;

namespace SICAFIN.Application.Ahorros.Consultas;

public sealed record ObtenerCuentaAhorro(string NumeroCuenta) : IConsulta<CuentaAhorroDto>;
