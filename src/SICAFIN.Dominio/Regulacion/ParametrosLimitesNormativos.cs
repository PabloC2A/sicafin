using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.Regulacion;

/// <summary>
/// Valores normativos vigentes leídos desde <c>reg_parametro_normativo</c> sin constantes fijas
/// en el dominio.
/// </summary>
public sealed record ParametrosLimitesNormativos(
    Dinero? TopeActivos = null,
    Tasa? PctAhorroSocio = null,
    Tasa? PctCreditoSocio = null,
    Tasa? PctActivoFijo = null,
    Dinero? UmbralResu = null,
    int? DiasAcumuladoUmbral = null,
    bool? TopeResuInclusivo = null,
    bool? Lim5RegimenArranque = null,
    int? Lim5MinSociosConSaldo = null,
    Dinero? Lim5MinTotalDepositos = null);

/// <summary>
/// Magnitudes proyectadas de una operación o estado institucional para evaluar los límites
/// prudenciales aplicables. Solo los límites con datos presentes en el contexto son evaluados.
/// </summary>
public sealed record ContextoLimitesPrudenciales(
    Dinero? ActivosProyectados = null,
    Dinero? AhorroSocioProyectado = null,
    Dinero? DepositosTotales = null,
    Dinero? CreditoSocioProyectado = null,
    Dinero? ActivosTotales = null,
    Dinero? ActivosFijosProyectados = null,
    int? CantidadOficinasProyectadas = null,
    int? SociosConSaldoActuales = null,
    Dinero? TotalDepositosActuales = null);
