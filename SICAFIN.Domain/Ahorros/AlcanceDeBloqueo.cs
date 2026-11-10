namespace SICAFIN.Domain.Ahorros;

/// <summary>
/// Qué operaciones de ventanilla frena un bloqueo de la cuenta. El bloqueo total es el de créditos y el de débitos a la vez.
/// </summary>
public enum AlcanceDeBloqueo
{
    /// <summary>No admite abonos de ventanilla (depósitos).</summary>
    Creditos = 1,

    /// <summary>No admite que salga dinero por ventanilla (retiros).</summary>
    Debitos = 2,

    /// <summary>No admite ninguna operación de ventanilla: créditos y débitos.</summary>
    Total = 3
}
