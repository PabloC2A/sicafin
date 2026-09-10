namespace SICAFIN.Domain.Catalogos;

public interface IMonedaRepositorio
{
    Task<Moneda?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default);
    Task<Moneda?> ObtenerPorCodigoAsync(string codigo, CancellationToken ct = default);
    Task<IReadOnlyList<Moneda>> ListarAsync(bool soloActivas = false, CancellationToken ct = default);
    Task AgregarAsync(Moneda moneda, CancellationToken ct = default);
    void Actualizar(Moneda moneda);
}
