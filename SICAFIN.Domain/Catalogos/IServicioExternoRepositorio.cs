namespace SICAFIN.Domain.Catalogos;

public interface IServicioExternoRepositorio
{
    Task<ServicioExterno?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default);
    Task<ServicioExterno?> ObtenerPorNombreAsync(string nombre, CancellationToken ct = default);
    Task<IReadOnlyList<ServicioExterno>> ListarAsync(bool soloHabilitados = false, CancellationToken ct = default);
    Task AgregarAsync(ServicioExterno servicio, CancellationToken ct = default);
    void Actualizar(ServicioExterno servicio);
}
