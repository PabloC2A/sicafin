namespace SICAFIN.Domain.Creditos;

public enum TipoTransaccionCredito
{
    Desembolso = 1,
    Pago = 2,
    /// <summary>Anulación del último pago (equiv. loan_transaction_relation).</summary>
    Reversion = 3,
    /// <summary>Excedente sobre lo adeudado: queda a favor del socio (pasivo).</summary>
    Sobrepago = 4,
    /// <summary>Regeneración de tabla por reestructura aprobada.</summary>
    Reestructura = 5,
    /// <summary>Cobro ejecutado al garante solidario.</summary>
    EjecucionGarante = 6,
    /// <summary>Devolución en efectivo del saldo a favor (credit balance refund).</summary>
    ReembolsoFavor = 7,
    /// <summary>Condonación de un cargo (equiv. WAIVE_CHARGES): sin efectivo,
    /// deja rastro auditable del valor exonerado.</summary>
    Exoneracion = 8
}
