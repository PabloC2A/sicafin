using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Application.Caja.Consultas;

/// <summary>Movimientos de ventanilla en el rango (día operativo): base del flujo de caja.</summary>
[RequierePermiso(Permisos.InicioInstitucional)]
public sealed record ListarMovimientosCaja(DateOnly Desde, DateOnly Hasta)
    : IConsulta<IReadOnlyList<Dtos.MovimientoCajaDto>>;
