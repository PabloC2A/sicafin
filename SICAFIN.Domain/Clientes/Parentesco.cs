namespace SICAFIN.Domain.Clientes;

/// <summary>
/// Parentesco con el cliente.
/// Se usa también como referencia personal / garante para la caja.
/// </summary>
public enum Parentesco
{
    Conyuge = 1,
    Hijo = 2,
    Padre = 3,
    Madre = 4,
    Hermano = 5,
    ReferenciaPersonal = 6,
    Garante = 7,
    Otro = 8
}
