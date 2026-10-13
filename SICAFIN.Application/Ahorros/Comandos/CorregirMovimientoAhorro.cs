using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Ahorros.Comandos;

/// <summary>
/// Deshace un depósito o un retiro registrado por error. El libro no se reescribe: se registra un movimiento de sentido
/// contrario en la fecha operativa, con su asiento inverso, y el original queda marcado como reversado. Si fue en
/// efectivo, el efectivo se corrige en el mismo turno, que debe seguir abierto y ser del mismo cajero. Solo mientras el
/// interés no haya contado el movimiento (el mismo día); después se corrige con una operación compensatoria. Devuelve el
/// identificador del movimiento de reverso.
/// </summary>
[RequierePermiso(Permisos.AhorrosCorregir)]
public sealed record DeshacerMovimientoAhorro(
    Guid CuentaId,
    Guid MovimientoId,
    string Motivo,
    string UsuarioId) : IComando<Guid>;

/// <summary>
/// Corrige el monto de un depósito o un retiro: deshace el movimiento y registra de nuevo uno por
/// <paramref name="NuevoMonto"/>, con el mismo medio de pago, en una sola operación (o se hace todo o no se hace nada).
/// Las reglas de <see cref="DeshacerMovimientoAhorro"/> aplican igual. Devuelve el identificador del movimiento nuevo.
/// </summary>
[RequierePermiso(Permisos.AhorrosCorregir)]
public sealed record AjustarMovimientoAhorro(
    Guid CuentaId,
    Guid MovimientoId,
    decimal NuevoMonto,
    string Motivo,
    string UsuarioId) : IComando<Guid>;
