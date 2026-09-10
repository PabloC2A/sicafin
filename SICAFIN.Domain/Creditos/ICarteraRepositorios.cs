namespace SICAFIN.Domain.Creditos;

public interface IHistorialOficialRepositorio
{
    Task AgregarAsync(HistorialOficialCredito historial, CancellationToken ct = default);
    Task<IReadOnlyList<HistorialOficialCredito>> ListarPorCreditoAsync(Guid creditoId, CancellationToken ct = default);
}

public interface IVerificacionBuroRepositorio
{
    Task AgregarAsync(VerificacionBuro verificacion, CancellationToken ct = default);
    Task<IReadOnlyList<VerificacionBuro>> ListarPorCreditoAsync(Guid creditoId, CancellationToken ct = default);
}
