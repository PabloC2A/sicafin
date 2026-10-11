using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Ahorros.Comandos;

/// <summary>
/// Asigna un cargo del catálogo a una cuenta de ahorros (addCharge de Fineract). Los valores que no se indican salen
/// de la definición del cargo: <paramref name="Valor"/> es el monto (o porcentaje) y <paramref name="FechaVencimiento"/>
/// es obligatoria para un cargo de fecha específica y es el ancla de uno semanal. Un <paramref name="Valor"/> distinto
/// del catálogo equivale a un descuento y exige además el permiso de ContabilidadRegistrar, como exonerar.
/// </summary>
[RequierePermiso(Permisos.AhorrosOperar)]
public sealed record AsignarCargoACuentaAhorro(
    Guid CuentaId,
    Guid CargoId,
    string UsuarioId,
    DateOnly? FechaVencimiento = null,
    decimal? Valor = null,
    int? MesCobro = null,
    int? DiaCobro = null,
    int? Intervalo = null) : IComando<Guid>;

/// <summary>Cobra un cargo de la cuenta contra su saldo (todo lo pendiente si no se indica el monto).</summary>
[RequierePermiso(Permisos.AhorrosOperar)]
public sealed record PagarCargoCuentaAhorro(Guid CargoCuentaId, string UsuarioId, decimal? Monto = null) : IComando<Guid>;

/// <summary>Perdona lo pendiente de un cargo de la cuenta. Es una concesión contable: exige motivo.</summary>
[RequierePermiso(Permisos.ContabilidadRegistrar)]
public sealed record ExonerarCargoCuentaAhorro(Guid CargoCuentaId, string Motivo, string UsuarioId) : IComando<Guid>;

/// <summary>Da de baja un cargo recurrente de la cuenta: deja de cobrarse.</summary>
[RequierePermiso(Permisos.ContabilidadRegistrar)]
public sealed record InactivarCargoCuentaAhorro(Guid CargoCuentaId, string UsuarioId) : IComando<Guid>;

/// <summary>
/// Cobra los cargos de cuentas activas cuyo vencimiento llegó (job PayDueSavingsCharges de Fineract). Cada cargo es
/// independiente: el que no tiene saldo, o cuyo asiento se rechazaría, se cuenta como omitido y no frena a los demás.
/// </summary>
[RequierePermiso(Permisos.ContabilidadRegistrar)]
public sealed record PagarCargosVencidosAhorro(string UsuarioId) : IComando<ResumenCargosVencidos>;

/// <summary>
/// Cuántos cobros se hicieron, cuántos cargos quedaron sin cobrar por falta de saldo, cuánto se cobró y cuántos se
/// omitieron porque su asiento se rechazaría (agencia con el día cerrado, cuenta de ingreso inactiva, sin mapeo).
/// </summary>
public sealed record ResumenCargosVencidos(int Cobros, int SinSaldo, decimal MontoCobrado, int Rechazados = 0);
