namespace SICAFIN.Aplicacion.Puertos.AuditoriaInterna;

public enum RecursoListadoAuditoria { Auditorias, Planes, Revisiones }

public sealed record FiltroListadoAuditoria(string Busqueda, string Filtro, int Pagina, int TamanoPagina);

public sealed record FilaListadoAuditoria(
    string Id, string Referencia, string Tipo, string Fecha, string FechaHasta, string Estado, string Descripcion);

public sealed record PaginaListadoAuditoria(int Pagina, long TotalRegistros, IReadOnlyList<FilaListadoAuditoria> Filas);

public interface IListarAuditoriaRepositorio
{
    Task<PaginaListadoAuditoria> ListarAsync(RecursoListadoAuditoria recurso, FiltroListadoAuditoria filtro, CancellationToken ct);
}
