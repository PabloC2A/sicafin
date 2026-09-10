using SICAFIN.Application.Common;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Clientes;

namespace SICAFIN.Application.Clientes.Handlers;

internal sealed class ListarSucursalesHandler
    : IManejadorConsulta<ListarSucursales, IReadOnlyList<Dtos.SucursalDto>>
{
    private readonly ISucursalRepositorio _sucursales;

    public ListarSucursalesHandler(ISucursalRepositorio sucursales)
    {
        _sucursales = sucursales;
    }

    public async Task<Resultado<IReadOnlyList<Dtos.SucursalDto>>> Handle(
        ListarSucursales consulta, CancellationToken ct)
    {
        var sucursales = await _sucursales.ObtenerTodasAsync(ct);
        var dtos = sucursales.Select(ClienteMapper.ADto).ToList();
        return dtos.AsReadOnly();
    }
}
