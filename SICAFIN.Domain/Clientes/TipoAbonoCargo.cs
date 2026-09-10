namespace SICAFIN.Domain.Clientes;

/// <summary>
/// Qué tipo de abono es: pago con dinero o exoneración (perdón).
/// Equivale a los dos ClientTransactionType de m_client_transaction.
/// </summary>
public enum TipoAbonoCargo
{
    Pago = 1,
    Exoneracion = 2
}
