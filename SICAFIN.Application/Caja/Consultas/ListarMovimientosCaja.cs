using SICAFIN.Application.Common;

namespace SICAFIN.Application.Caja.Consultas;

/// <summary>Movimientos de ventanilla en el rango (día operativo): base del flujo de caja.</summary>
public sealed record ListarMovimientosCaja(DateOnly Desde, DateOnly Hasta)
    : IConsulta<IReadOnlyList<Dtos.MovimientoCajaDto>>;
