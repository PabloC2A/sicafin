namespace SICAFIN.Domain.Auditoria;

public interface IAuditoriaRepositorio
{
    Task AgregarAsync(AuditoriaComando registro, CancellationToken ct = default);
    Task<IReadOnlyList<AuditoriaComando>> ListarAsync(DateOnly desde, DateOnly hasta, CancellationToken ct = default);
}
