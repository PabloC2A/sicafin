using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Application.Aportes.Consultas;

[RequierePermiso(Permisos.AhorrosConsultar)]
public sealed record ListarCuentasAporte(Guid ClienteId)
    : IConsulta<IReadOnlyList<Dtos.CuentaAporteDto>>;
