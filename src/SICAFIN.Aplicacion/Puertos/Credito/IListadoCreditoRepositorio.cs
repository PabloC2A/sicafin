using SICAFIN.Aplicacion.Puertos;

namespace SICAFIN.Aplicacion.Puertos.Credito;

public sealed record FiltroListadoCredito(
    string Busqueda, string Estado, int Pagina, int TamanoPagina, bool Solicitudes, bool BuscarIdentificacion = false);

public sealed record FilaListadoCredito(
    string CreditoId, string SolicitudId, string NumeroOperacion, string NombreSocio,
    string IdentificacionEnmascarada, string Estado, long MontoCentavos);

public sealed record PaginaListadoCredito(
    IReadOnlyList<FilaListadoCredito> Filas, long TotalRegistros, IReadOnlyDictionary<string, long> ConteosPorEstado);

/// <summary>Proyección de solo lectura de créditos o solicitudes.</summary>
public interface IListadoCreditoRepositorio
{
    Task<PaginaListadoCredito> ListarAsync(ITransaccionUnidadDeTrabajo transaccion, FiltroListadoCredito filtro, CancellationToken ct);
}
