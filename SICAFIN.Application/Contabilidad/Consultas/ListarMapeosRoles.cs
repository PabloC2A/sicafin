using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Application.Contabilidad.Dtos;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Contabilidad.Consultas;

[RequierePermiso(Permisos.ContabilidadConsultar)]
public sealed record ListarMapeosRolProducto(Guid ProductoId)
    : IConsulta<IReadOnlyList<MapeoRolProductoDto>>;

[RequierePermiso(Permisos.ContabilidadConsultar)]
public sealed record ListarMapeosRolCredito(Guid ProductoCreditoId)
    : IConsulta<IReadOnlyList<MapeoRolCreditoDto>>;

[RequierePermiso(Permisos.ContabilidadConsultar)]
public sealed record ListarMapeosRolAporte(Guid ProductoAporteId)
    : IConsulta<IReadOnlyList<MapeoRolAporteDto>>;

[RequierePermiso(Permisos.ContabilidadConsultar)]
public sealed record ListarMapeosActividadFinanciera
    : IConsulta<IReadOnlyList<MapeoActividadFinancieraDto>>;
