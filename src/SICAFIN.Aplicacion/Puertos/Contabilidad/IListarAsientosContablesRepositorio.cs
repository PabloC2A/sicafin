namespace SICAFIN.Aplicacion.Puertos.Contabilidad;

/// <summary>Filtros de la consulta contable; el período se expresa mediante su año y mes.</summary>
public sealed record FiltroAsientosContables(
    string Busqueda,
    string Periodo,
    string Estado,
    string FechaDesde,
    string FechaHasta,
    int Pagina,
    int TamanoPagina);

/// <summary>Proyección contable sin datos de usuarios, socios ni detalles de partidas.</summary>
public sealed record FilaListadoAsientoContable(
    string AsientoId,
    string Numero,
    string Fecha,
    string Periodo,
    string Tipo,
    string Estado,
    string Glosa,
    string Origen,
    long TotalDebeCentavos,
    long TotalHaberCentavos,
    bool PuedeAprobar,
    bool PuedeRechazar,
    bool PuedeRevertir,
    bool PuedeAprobarReverso);

/// <summary>Página solicitada del listado de asientos contables.</summary>
public sealed record PaginaAsientosContables(int Pagina, long TotalRegistros, IReadOnlyList<FilaListadoAsientoContable> Filas);

/// <summary>Consulta el listado contable usando una instantánea de solo lectura.</summary>
public interface IListarAsientosContablesRepositorio
{
    /// <summary>Cuenta y obtiene los asientos que coinciden con los filtros.</summary>
    Task<PaginaAsientosContables> ListarAsync(FiltroAsientosContables filtro, CancellationToken cancellationToken);
}
