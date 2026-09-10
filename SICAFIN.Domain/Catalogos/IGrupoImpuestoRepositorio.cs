namespace SICAFIN.Domain.Catalogos;

public interface IGrupoImpuestoRepositorio
{
    Task<GrupoImpuesto?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default);
    Task<GrupoImpuesto?> ObtenerPorNombreAsync(string nombre, CancellationToken ct = default);
    Task<IReadOnlyList<GrupoImpuesto>> ListarAsync(bool soloActivos = false, CancellationToken ct = default);
    Task AgregarAsync(GrupoImpuesto grupo, CancellationToken ct = default);
    void Actualizar(GrupoImpuesto grupo);
}
