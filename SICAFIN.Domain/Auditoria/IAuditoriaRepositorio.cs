namespace SICAFIN.Domain.Auditoria;

public interface IAuditoriaRepositorio
{
    Task<(IReadOnlyList<ActividadSocioRegistro> Items, int Total)> ListarSocioAsync(Guid socioId, DateTime? desde, DateTime? hasta, int pagina, int? tamanoPagina = 10, CancellationToken ct = default);
    Task AgregarAsync(AuditoriaComando registro, CancellationToken ct = default);
    Task<IReadOnlyList<AuditoriaComando>> ListarAsync(DateOnly desde, DateOnly hasta, CancellationToken ct = default);
}
