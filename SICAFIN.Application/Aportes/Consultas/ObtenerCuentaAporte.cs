using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Application.Aportes.Dtos;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Application.Aportes.Consultas;

[RequierePermiso(Permisos.AhorrosConsultar)]
public sealed record ObtenerCuentaAporte(string NumeroCuenta) : IConsulta<CuentaAporteDto>;
