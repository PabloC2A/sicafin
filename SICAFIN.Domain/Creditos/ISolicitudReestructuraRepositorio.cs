namespace SICAFIN.Domain.Creditos;

public interface ISolicitudReestructuraRepositorio
{
    Task<SolicitudReestructura?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<SolicitudReestructura>> ListarPorCreditoAsync(Guid creditoId, CancellationToken ct = default);
    Task AgregarAsync(SolicitudReestructura solicitud, CancellationToken ct = default);
    void Actualizar(SolicitudReestructura solicitud);
}
