using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Application.Contabilidad.Dtos;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Contabilidad.Consultas;

/// <summary>Cierres de una agencia, del más reciente al más antiguo. Solo el primero se puede eliminar.</summary>
[RequierePermiso(Permisos.ContabilidadConsultar)]
public sealed record ListarCierresContables(Guid SucursalId)
    : IConsulta<IReadOnlyList<CierreContableDto>>;
