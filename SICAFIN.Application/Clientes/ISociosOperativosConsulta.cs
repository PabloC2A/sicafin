using SICAFIN.Application.Clientes.Dtos;

namespace SICAFIN.Application.Clientes;

public interface ISociosOperativosConsulta
{
    Task<ListaPaginada<SocioOperativoDto>> BuscarAsync(string? busqueda, int pagina, int tamanoPagina, CancellationToken ct);
    Task<SocioOperativoDto?> ObtenerAsync(Guid clienteId, CancellationToken ct);
}
