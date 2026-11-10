using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Catalogos.Comandos;

/// <summary>
/// Resumen de una corrida del cierre: mora, cargos vencidos, interés y provisión de la noche.
/// </summary>
public sealed record ResumenCierreDiario(
    DateOnly Fecha,
    int CalificadosMora,
    bool InteresEjecutado,
    int CuentasConInteres,
    int CargosCobrados = 0,
    int CargosSinSaldo = 0,
    int CargosRechazados = 0,
    int CuentasInactivadas = 0,
    int CuentasDormidas = 0,
    int CuentasAbandonadas = 0);

/// <summary>
/// Cierre operativo de la noche (CIERRE-DIARIO): orquesta por pasos
/// MORA-DIARIA → CARGOS-AHORRO-VENCIDOS → INACTIVIDAD-AHORRO → INTERES-AHORRO-MENSUAL → PROVISION-MENSUAL. Cada paso
/// guarda su propia unidad de trabajo y bitácora; el cierre solo coordina.
/// </summary>
[RequierePermiso(Permisos.ContabilidadRegistrar)]
public sealed record ProcesarCierreDiarioSistema(string UsuarioId) : IComando<ResumenCierreDiario>;
