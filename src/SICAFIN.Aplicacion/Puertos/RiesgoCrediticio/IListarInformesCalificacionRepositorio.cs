namespace SICAFIN.Aplicacion.Puertos.RiesgoCrediticio;

public sealed record FiltroInformesCalificacion(string Busqueda, string Estado, int Pagina, int TamanoPagina);

public sealed record FilaInformeCalificacion(string InformeCalificacionId, string FechaCorte, string Estado, string FechaPresentacion);

public sealed record PaginaInformesCalificacion(IReadOnlyList<FilaInformeCalificacion> Filas, long TotalRegistros, int Pagina);

/// <summary>Consulta de solo lectura de informes de calificación trimestral.</summary>
public interface IListarInformesCalificacionRepositorio
{
    Task<PaginaInformesCalificacion> ListarAsync(FiltroInformesCalificacion filtro, CancellationToken ct);
}
