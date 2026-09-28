using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Dtos;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Contabilidad.Consultas;

[RequierePermiso(Permisos.ContabilidadConsultar)]
public sealed record ConsultarBalanceComprobacion(
    int Anio,
    int Mes
) : IConsulta<IReadOnlyList<BalanceLineaDto>>;
