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
/// Subconjunto de chargeTimeType de Fineract para la caja.
/// </summary>
public enum MomentoCargo
{
    /// <summary>Una vez, al inscribir al cliente.</summary>
    Inscripcion = 1,
    /// <summary>Manual: multa o cobro impuesto por caja en cualquier momento.</summary>
    Manual = 2,
    /// <summary>Mora automática del crédito (Fase 2, con módulo Créditos).</summary>
    Mora = 3
}
