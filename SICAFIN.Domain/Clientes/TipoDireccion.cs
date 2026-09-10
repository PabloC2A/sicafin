namespace SICAFIN.Domain.Clientes;

/// <summary>
/// Equivale a m_client_address.address_type_id (CodeValue) de Fineract.
/// Sin tabla de códigos por ahora: enum fijo para caja comunal.
/// </summary>
public enum TipoDireccion
{
    Domicilio = 1,
    Negocio = 2,
    Referencia = 3,
    Correspondencia = 4
}
