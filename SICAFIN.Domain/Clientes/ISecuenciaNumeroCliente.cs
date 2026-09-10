namespace SICAFIN.Domain.Clientes;

/// <summary>
/// Puerto para obtener el siguiente secuencial de numeración de clientes por
/// sucursal. La implementación vive en Infrastructure y persiste el contador,
/// de modo que el número es único aunque haya concurrencia. Los huecos de
/// secuencia por transacciones revertidas son aceptables (igual que en
/// Fineract, donde el PK consumido no se reutiliza).
/// </summary>
public interface ISecuenciaNumeroCliente
{
    Task<int> SiguienteAsync(Guid sucursalId, CancellationToken ct = default);
}
