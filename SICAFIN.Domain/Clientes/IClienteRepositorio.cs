namespace SICAFIN.Domain.Clientes;

public interface IClienteRepositorio
{
    Task<Cliente?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default);
    Task<Cliente?> ObtenerPorDocumentoAsync(string numeroDocumento, CancellationToken ct = default);
    Task<Cliente?> ObtenerPorNumeroClienteAsync(string numeroCliente, CancellationToken ct = default);
    Task<Cliente?> ObtenerPorIdentificadorAsync(TipoDocumento tipo, string numero, CancellationToken ct = default);
    /// <summary>
    /// Indica si el oficial tiene clientes vigentes asignados
    /// (estados no terminales: todo menos Cerrado, Rechazado y Retirado).
    /// </summary>
    Task<bool> TieneClientesVigentesAsync(Guid oficialId, CancellationToken ct = default);
    Task AgregarAsync(Cliente cliente, CancellationToken ct = default);
    void Actualizar(Cliente cliente);
    Task<IReadOnlyDictionary<EstadoCliente, int>> ContarPorEstadoAsync(CancellationToken ct = default);
    Task<(IReadOnlyList<Cliente> Items, int Total)> ListarAsync(
        string? busqueda = null,
        EstadoCliente? estado = null,
        int pagina = 1,
        int tamanoPagina = 20,
        CancellationToken ct = default);
}
