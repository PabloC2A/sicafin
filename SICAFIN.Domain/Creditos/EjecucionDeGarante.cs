namespace SICAFIN.Domain.Creditos;

/// <summary>
/// Resultado de ejecutar a un garante: el monto cobrado y cómo se imputó a la deuda. Lo que excede la deuda queda a favor del
/// socio (<paramref name="Sobrepago"/>).
/// </summary>
public readonly record struct EjecucionDeGarante(
    int Indice, decimal Monto, decimal ACapital, decimal AInteres, decimal AMora, decimal ACargo, decimal Sobrepago)
{
    /// <summary>Permite <c>var (indice, monto) = credito.EjecutarGarante(...)</c>.</summary>
    public void Deconstruct(out int indice, out decimal monto)
    {
        indice = Indice;
        monto = Monto;
    }
}
