namespace SICAFIN.Domain.Catalogos;

/// <summary>
/// Subconjunto de chargeAppliesTo de Fineract para la caja.
/// </summary>
public enum AplicaCargoA
{
    Cliente = 1,
    Ahorro = 2,
    Credito = 3
}

/// <summary>
/// Subconjunto de chargeTimeType de Fineract para la caja. Los tres primeros son los de siempre de la caja y se
/// aceptan para cualquier destino; del cuarto en adelante son los momentos de un cargo de ahorro (solo Ahorro).
/// </summary>
public enum MomentoCargo
{
    /// <summary>Una vez, al inscribir al cliente.</summary>
    Inscripcion = 1,
    /// <summary>Manual: multa o cobro impuesto por caja en cualquier momento.</summary>
    Manual = 2,
    /// <summary>Mora automática del crédito (Fase 2, con módulo Créditos).</summary>
    Mora = 3,

    /// <summary>En una fecha que se indica al asignarlo a la cuenta (SPECIFIED_DUE_DATE).</summary>
    FechaEspecifica = 4,
    /// <summary>Al abrir la cuenta (SAVINGS_ACTIVATION): se cobra solo en la apertura.</summary>
    ActivacionCuenta = 5,
    /// <summary>Al cerrar la cuenta (SAVINGS_CLOSURE).</summary>
    CierreCuenta = 6,
    /// <summary>En cada retiro (WITHDRAWAL_FEE): fijo o porcentaje del retiro.</summary>
    Retiro = 7,
    /// <summary>Una vez al año, en un mes y día fijos (ANNUAL_FEE).</summary>
    Anual = 8,
    /// <summary>Cada cierta cantidad de meses, en un día fijo (MONTHLY_FEE).</summary>
    Mensual = 9,
    /// <summary>Cada cierta cantidad de semanas (WEEKLY_FEE).</summary>
    Semanal = 10,
    /// <summary>Cuando la cuenta pasa a inactiva por falta de movimientos (SAVINGS_NOACTIVITY_FEE).</summary>
    SinActividad = 11,
    /// <summary>Por el uso del sobregiro (OVERDRAFT_FEE).</summary>
    Sobregiro = 12
}

/// <summary>
/// Cómo se calcula el monto del cargo (chargeCalculationType de Fineract). En ahorros solo se admiten estos dos.
/// </summary>
public enum TipoCalculoCargo
{
    /// <summary>Monto fijo en USD (FLAT).</summary>
    Fijo = 1,
    /// <summary>Porcentaje del monto de la transacción (PERCENT_OF_AMOUNT): retiro o saldo en inactividad.</summary>
    PorcentajeDelMonto = 2
}

public static class MomentoCargoExtensiones
{
    /// <summary>¿Es un momento propio de los cargos de ahorro (no de los tres de siempre de la caja)?</summary>
    public static bool EsMomentoDeAhorro(this MomentoCargo momento) => momento >= MomentoCargo.FechaEspecifica;

    /// <summary>Cargos que se repiten: anual, mensual y semanal (isRecurringFee de Fineract).</summary>
    public static bool EsRecurrente(this MomentoCargo momento) =>
        momento is MomentoCargo.Anual or MomentoCargo.Mensual or MomentoCargo.Semanal;

    /// <summary>
    /// Cargos que nacen de un evento de la cuenta y se cobran cada vez que ocurre (retiro, falta de actividad,
    /// sobregiro): nunca quedan «pagados» ni con saldo pendiente entre un evento y el siguiente.
    /// </summary>
    public static bool EsPorEvento(this MomentoCargo momento) =>
        momento is MomentoCargo.Retiro or MomentoCargo.SinActividad or MomentoCargo.Sobregiro;

    /// <summary>Momentos que un cargo puede tener para asignarse a un producto o a una cuenta de ahorro.</summary>
    public static bool AdmiteAhorro(this MomentoCargo momento) =>
        momento == MomentoCargo.Manual || momento.EsMomentoDeAhorro();
}
