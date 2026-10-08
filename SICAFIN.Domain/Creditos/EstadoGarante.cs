namespace SICAFIN.Domain.Creditos;

public enum EstadoGarante
{
    Activo = 1,
    Ejecutado = 2,
    Liberado = 3,
    /// <summary>Retirado en solicitud (equiv. WITHDRAWN: se conserva el rastro).</summary>
    Retirado = 4
}
