namespace SICAFIN.Aplicacion.Puertos.Reportes;

/// <summary>Período y versión de las emisiones históricas.</summary>
public sealed record FiltroEmisionesFinancieras(string Periodo, int? Version, int Pagina, int TamanoPagina);

/// <summary>Resumen de una emisión, sin información de firmantes ni documentos.</summary>
public sealed record FilaEmisionFinanciera(
    string ReporteEmitidoId, string Periodo, string FechaCorte, string TipoEstado,
    int Version, string Estado, int CantidadLineas);

/// <summary>Página de emisiones con totales para los filtros vigentes.</summary>
public sealed record PaginaEmisionesFinancieras(
    int Pagina, long TotalRegistros, long TotalFirmados, long TotalReemplazos,
    IReadOnlyList<FilaEmisionFinanciera> Filas);

/// <summary>Consulta de solo lectura del historial de estados financieros.</summary>
public interface IListarEmisionesFinancierasRepositorio
{
    Task<PaginaEmisionesFinancieras> ListarAsync(FiltroEmisionesFinancieras filtro, CancellationToken cancellationToken);
}
