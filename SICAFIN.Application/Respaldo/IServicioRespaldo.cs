namespace SICAFIN.Application.Respaldo;

/// <summary>
/// Puerto de respaldo del libro SQLite. La UI depende de esta
/// abstracción; Infrastructure.Respaldo la implementa.
/// </summary>
public interface IServicioRespaldo
{
    Task<string> CrearAsync(string destinoDir, CancellationToken ct = default);
}
