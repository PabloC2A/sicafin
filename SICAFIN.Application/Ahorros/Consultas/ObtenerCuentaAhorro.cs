using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Application.Ahorros.Dtos;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Application.Ahorros.Consultas;

[RequierePermiso(Permisos.AhorrosConsultar)]
public sealed record ObtenerCuentaAhorro(string NumeroCuenta) : IConsulta<CuentaAhorroDto>;
