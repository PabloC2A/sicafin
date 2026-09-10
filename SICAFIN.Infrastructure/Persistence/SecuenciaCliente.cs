namespace SICAFIN.Infrastructure.Persistence;

/// <summary>
/// Contador persistente de numeración de clientes por sucursal.
/// Equivalente al registro SOCIOS de CONTADOR.DBF del sistema legacy.
/// El incremento participa en la misma unidad de trabajo que la creación
/// del cliente, por lo que no hay ventana entre reservar el número y usarlo.
/// </summary>
public sealed class SecuenciaCliente
{
    public Guid SucursalId { get; private set; }
    public int UltimoNumero { get; private set; }

    private SecuenciaCliente() { }

    public SecuenciaCliente(Guid sucursalId)
    {
        SucursalId = sucursalId;
        UltimoNumero = 0;
    }

    public int Avanzar()
    {
        UltimoNumero++;
        return UltimoNumero;
    }
}
