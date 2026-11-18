using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Application.Contabilidad.Dtos;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Application.Contabilidad.Consultas;

[AccesoAutenticado]
public sealed record ListarPlanCuentas(
    bool SoloActivas = true
) : IConsulta<IReadOnlyList<CuentaDto>>;

[RequierePermiso(Permisos.ContabilidadConsultar)]
public sealed record ListarMapeosMediosPago
    : IConsulta<IReadOnlyList<MapeoMedioPagoDto>>;
