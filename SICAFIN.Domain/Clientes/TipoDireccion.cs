namespace SICAFIN.Domain.Clientes;

/// <summary>
/// Tipo de dirección del cliente.
/// Sin tabla de códigos por ahora: enum fijo para caja comunal.
/// </summary>
public enum TipoDireccion
{
    Domicilio = 1,
    Negocio = 2,
    Referencia = 3,
    Correspondencia = 4
}
