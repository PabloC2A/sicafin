using SICAFIN.Application.Common;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Clientes;

namespace SICAFIN.Application.Clientes.Handlers;

internal sealed class ListarClientesHandler
    : IManejadorConsulta<ListarClientes, Dtos.ListaPaginada<Dtos.ClienteDto>>
{
    private readonly IClienteRepositorio _clientes;

    public ListarClientesHandler(IClienteRepositorio clientes)
    {
        _clientes = clientes;
    }

    public async Task<Resultado<Dtos.ListaPaginada<Dtos.ClienteDto>>> Handle(
        ListarClientes consulta, CancellationToken ct)
    {
        EstadoCliente? estado = Enum.TryParse<EstadoCliente>(consulta.Estado, true, out var e) ? e : null;
        var pagina = Math.Max(1, consulta.Pagina);
        var tamano = Math.Clamp(consulta.TamanoPagina, 1, 100);

        var (items, total) = await _clientes.ListarAsync(
            consulta.Busqueda,
            estado,
            pagina,
            tamano,
            ct);

        var dtos = items.Select(ClienteMapper.ADto).ToList();
        var totalPaginas = (int)Math.Ceiling(total / (double)tamano);

        return new Dtos.ListaPaginada<Dtos.ClienteDto>(
            dtos,
            total,
            pagina,
            tamano,
            totalPaginas);
    }
}
