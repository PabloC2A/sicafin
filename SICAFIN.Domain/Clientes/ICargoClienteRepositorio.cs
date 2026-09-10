namespace SICAFIN.Domain.Clientes;

public interface ICargoClienteRepositorio
{
    Task<CargoCliente?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<CargoCliente>> ListarPorClienteAsync(Guid clienteId, CancellationToken ct = default);
    Task<bool> ExistePendienteAsync(Guid clienteId, Guid cargoId, CancellationToken ct = default);
    Task AgregarAsync(CargoCliente cargo, CancellationToken ct = default);
    void Actualizar(CargoCliente cargo);
}
