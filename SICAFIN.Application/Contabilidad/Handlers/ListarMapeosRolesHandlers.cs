using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Consultas;
using SICAFIN.Application.Contabilidad.Dtos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Contabilidad.Handlers;

internal sealed class ListarMapeosRolProductoHandler(IMapeoRolProductoRepositorio mapeos)
    : IManejadorConsulta<ListarMapeosRolProducto, IReadOnlyList<MapeoRolProductoDto>>
{
    public async Task<Resultado<IReadOnlyList<MapeoRolProductoDto>>> Handle(
        ListarMapeosRolProducto consulta, CancellationToken ct)
    {
        var lista = await mapeos.ListarPorProductoAsync(consulta.ProductoId, ct);
        IReadOnlyList<MapeoRolProductoDto> dtos = lista
            .Select(m => new MapeoRolProductoDto(
                m.Id, m.ProductoId, m.Rol.ToString(),
                m.MedioPagoId == MapeoRolProducto.CanalPorDefecto ? null : m.MedioPagoId,
                m.CuentaCodigo))
            .ToList()
            .AsReadOnly();
        return Resultado<IReadOnlyList<MapeoRolProductoDto>>.Exitoso(dtos);
    }
}

internal sealed class ListarMapeosRolCreditoHandler(IMapeoRolCreditoRepositorio mapeos)
    : IManejadorConsulta<ListarMapeosRolCredito, IReadOnlyList<MapeoRolCreditoDto>>
{
    public async Task<Resultado<IReadOnlyList<MapeoRolCreditoDto>>> Handle(
        ListarMapeosRolCredito consulta, CancellationToken ct)
    {
        var lista = await mapeos.ListarPorProductoAsync(consulta.ProductoCreditoId, ct);
        IReadOnlyList<MapeoRolCreditoDto> dtos = lista
            .Select(m => new MapeoRolCreditoDto(
                m.Id, m.ProductoCreditoId, m.Rol.ToString(),
                m.MedioPagoId == MapeoRolCredito.CanalPorDefecto ? null : m.MedioPagoId,
                m.CuentaCodigo))
            .ToList()
            .AsReadOnly();
        return Resultado<IReadOnlyList<MapeoRolCreditoDto>>.Exitoso(dtos);
    }
}

internal sealed class ListarMapeosActividadFinancieraHandler(IMapeoActividadFinancieraRepositorio mapeos)
    : IManejadorConsulta<ListarMapeosActividadFinanciera, IReadOnlyList<MapeoActividadFinancieraDto>>
{
    public async Task<Resultado<IReadOnlyList<MapeoActividadFinancieraDto>>> Handle(
        ListarMapeosActividadFinanciera consulta, CancellationToken ct)
    {
        var lista = await mapeos.ListarAsync(ct);
        IReadOnlyList<MapeoActividadFinancieraDto> dtos = lista
            .OrderBy(m => m.Actividad)
            .Select(m => new MapeoActividadFinancieraDto(m.Id, m.Actividad.ToString(), m.CuentaCodigo))
            .ToList()
            .AsReadOnly();
        return Resultado<IReadOnlyList<MapeoActividadFinancieraDto>>.Exitoso(dtos);
    }
}
