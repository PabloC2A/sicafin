using SICAFIN.Application.Common;

namespace SICAFIN.Application.Catalogos.Comandos;

/// <summary>
/// Resumen de una corrida del cierre: mora siempre, interés solo el día de cierre.
/// </summary>
public sealed record ResumenCierreDiario(
    DateOnly Fecha,
    int CalificadosMora,
    bool InteresEjecutado,
    int CuentasConInteres);

/// <summary>
/// Cierre operativo de la noche (CIERRE-DIARIO): orquesta por pasos
/// MORA-DIARIA → INTERES-AHORRO-MENSUAL (solo día de cierre). Cada paso
/// guarda su propia unidad de trabajo y bitácora; el cierre solo coordina.
/// </summary>
public sealed record ProcesarCierreDiarioSistema(string UsuarioId) : IComando<ResumenCierreDiario>;
