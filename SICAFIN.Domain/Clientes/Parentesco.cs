namespace SICAFIN.Domain.Clientes;

/// <summary>
/// Equivale a m_family_members.relationship_cv_id (CodeValue) de Fineract.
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
