using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.Ahorro;

/// <summary>
/// Movimiento inmutable de ahorro asociado a una transacción contabilizada (<c>aho_movimiento_ahorro</c>).
/// </summary>
public sealed record MovimientoAhorro(
    Guid MovimientoId,
    Guid TransaccionId,
    Guid CuentaAhorroId,
    Guid VersionProductoId,
    string Naturaleza,
    Dinero Valor,
    Dinero SaldoResultante,
    DateOnly FechaValor,
    int SecuenciaMovimiento,
    Guid? RevierteMovimientoId = null);
