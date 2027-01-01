namespace SICAFIN.Aplicacion.Puertos.ControlAcceso;

public sealed record FiltroEvidenciasIncidente(string Busqueda, int Pagina, int TamanoPagina);
public sealed record FilaEvidenciaIncidente(string ArchivoId, string Referencia, string RegistradoEn);
public sealed record PaginaEvidenciasIncidente(int Pagina, long TotalRegistros, IReadOnlyList<FilaEvidenciaIncidente> Filas);

public interface IListarEvidenciasIncidenteRepositorio
{
    Task<PaginaEvidenciasIncidente> ListarAsync(Guid actor, FiltroEvidenciasIncidente filtro, CancellationToken ct);
}
