namespace SICAFIN.Infrastructure.Persistence.Contabilidad;

/// <summary>
/// Secuencia global de numeración de asientos. Fila única.
/// </summary>
public sealed class SecuenciaAsiento
{
    public int Id { get; private set; }
    public int UltimoNumero { get; private set; }

    private SecuenciaAsiento() { }

    public SecuenciaAsiento(int id)
    {
        Id = id;
        UltimoNumero = 0;
    }

    public int Avanzar()
    {
        UltimoNumero++;
        return UltimoNumero;
    }
}
