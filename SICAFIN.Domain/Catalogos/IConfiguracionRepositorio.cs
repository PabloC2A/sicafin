namespace SICAFIN.Domain.Catalogos;

public interface IConfiguracionRepositorio
{
    Task<ConfiguracionSistema?> ObtenerPorClaveAsync(string clave, CancellationToken ct = default);
    Task<IReadOnlyList<ConfiguracionSistema>> ListarAsync(CancellationToken ct = default);
    Task AgregarAsync(ConfiguracionSistema configuracion, CancellationToken ct = default);
    void Actualizar(ConfiguracionSistema configuracion);
}
