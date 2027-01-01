namespace SICAFIN.Aplicacion.Puertos.Cobranza;

public sealed record FiltroListadoMora(string Busqueda, int Pagina, int TamanoPagina);

public sealed record PaginaListadoMora(
    long TotalRegistros, long TotalEtapaJudicial, int MaximoDiasMora, IReadOnlyList<CreditoEnMoraDatos> Filas);

public interface IListarCreditosEnMoraRepositorio
{
    Task<DateOnly?> ObtenerFechaOperativaAsync(CancellationToken ct);
    Task<PaginaListadoMora> ListarAsync(FiltroListadoMora filtro, DateOnly fechaCorte, int diasJudicial, CancellationToken ct);
}
