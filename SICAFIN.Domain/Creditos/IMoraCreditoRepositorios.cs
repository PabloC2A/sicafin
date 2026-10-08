namespace SICAFIN.Domain.Creditos;

public interface IEtiquetaMoraRepositorio
{
    Task<EtiquetaMoraCredito?> ObtenerPorCreditoAsync(Guid creditoId, CancellationToken ct = default);
    Task AgregarAsync(EtiquetaMoraCredito etiqueta, CancellationToken ct = default);
    void Actualizar(EtiquetaMoraCredito etiqueta);
}

public interface IPausaMoraRepositorio
{
    Task<IReadOnlyList<PausaMora>> ListarVigentesAsync(Guid creditoId, DateOnly fecha, CancellationToken ct = default);
    Task AgregarAsync(PausaMora pausa, CancellationToken ct = default);
}

public interface IProvisionCarteraRepositorio
{
    Task AgregarAsync(ProvisionCartera provision, CancellationToken ct = default);
    Task<IReadOnlyList<ProvisionCartera>> ListarPeriodoAsync(int anio, int mes, CancellationToken ct = default);
}

public interface IDevengoInteresRepositorio
{
    Task<DevengoInteresMensual?> ObtenerAsync(Guid creditoId, int anio, int mes, CancellationToken ct = default);
    Task<IReadOnlyList<DevengoInteresMensual>> ListarPeriodoAsync(int anio, int mes, CancellationToken ct = default);
    Task AgregarAsync(DevengoInteresMensual devengo, CancellationToken ct = default);
}
