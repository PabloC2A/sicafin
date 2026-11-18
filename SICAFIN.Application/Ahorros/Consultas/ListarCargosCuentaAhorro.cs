using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Application.Ahorros.Consultas;

[RequierePermiso(Permisos.AhorrosConsultar)]
public sealed record ListarCargosCuentaAhorro(Guid CuentaId)
    : IConsulta<IReadOnlyList<Dtos.CargoCuentaAhorroDto>>;
