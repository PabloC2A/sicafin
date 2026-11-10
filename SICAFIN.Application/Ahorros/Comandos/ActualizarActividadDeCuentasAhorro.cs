using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Ahorros.Comandos;

/// <summary>
/// Proceso nocturno de inactividad de las cuentas de ahorro. Por cada cuenta activa de un producto que sigue la
/// inactividad: pasa a inactiva (y cobra sus cargos «sin actividad») cuando supera los días sin movimiento del producto, a
/// dormida desde inactiva y a abandonada desde dormida: el interés causado se abona, el saldo pasa al pasivo por cuentas
/// inactivas y la cuenta se cierra. No toca cuentas con bloqueo, con fondos retenidos (para abandonarlas) ni depósitos a
/// plazo. Volver a correrlo el mismo día no cambia nada.
/// </summary>
[RequierePermiso(Permisos.ContabilidadRegistrar)]
public sealed record ActualizarActividadDeCuentasAhorro(string UsuarioId) : IComando<ResumenActividadDeCuentas>;

/// <summary>
/// Lo que hizo una corrida del proceso de inactividad: cuentas que pasaron a inactiva, a dormida y a abandonada; los cargos
/// «sin actividad» cobrados y los que no se cobraron por falta de saldo o porque su asiento se rechazaría; y las cuentas
/// dormidas que superaron el plazo pero no se abandonaron (fondos retenidos o sobregiro).
/// </summary>
public sealed record ResumenActividadDeCuentas(
    int Inactivadas,
    int Dormidas,
    int Abandonadas,
    int CargosCobrados,
    int CargosOmitidos,
    int AbandonosOmitidos);
