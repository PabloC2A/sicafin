using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.Ahorro;

/// <summary>Saldo registrado de un componente de ahorro de la cuenta (<c>aho_saldo_componente</c>).</summary>
public sealed record SaldoComponenteAhorro(
    Guid CuentaAhorroId,
    Guid ComponenteId,
    Dinero Saldo);
