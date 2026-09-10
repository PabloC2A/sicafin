namespace SICAFIN.Domain.Clientes;

/// <summary>
/// Equivale a ClientIdentifierStatus de Fineract (m_client_identifier.status).
/// 200 = activo, 100 = inactivo.
/// </summary>
public enum EstadoIdentificador
{
    Inactivo = 100,
    Activo = 200
}
