using SICAFIN.Application.Common;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Clientes;

namespace SICAFIN.Application.Clientes.Handlers;

internal sealed class ListarSucursalesHandler(
    ISucursalRepositorio sucursales)
    : IManejadorConsulta<ListarSucursales, IReadOnlyList<Dtos.SucursalDto>>
{
    public async Task<Resultado<IReadOnlyList<Dtos.SucursalDto>>> Handle(
        ListarSucursales consulta, CancellationToken ct)
    {
        var lista = await sucursales.ObtenerTodasAsync(ct);
        var dtos = lista.Select(ClienteMapper.ADto).ToList();
        return dtos.AsReadOnly();
    }
}
