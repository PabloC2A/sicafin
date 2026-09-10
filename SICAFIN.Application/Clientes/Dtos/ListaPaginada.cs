namespace SICAFIN.Application.Clientes.Dtos;

public sealed record ListaPaginada<T>(
    IReadOnlyList<T> Items,
    int Total,
    int Pagina,
    int TamanoPagina,
    int TotalPaginas);
