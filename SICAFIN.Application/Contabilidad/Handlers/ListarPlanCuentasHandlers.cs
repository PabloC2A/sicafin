using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Consultas;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Contabilidad.Handlers;

internal sealed class ListarPlanCuentasHandler(
    ICuentaContableRepositorio cuentas)
    : IManejadorConsulta<ListarPlanCuentas, IReadOnlyList<Dtos.CuentaDto>>
{
    public async Task<Resultado<IReadOnlyList<Dtos.CuentaDto>>> Handle(
        ListarPlanCuentas consulta, CancellationToken ct)
    {
        var lista = await cuentas.ListarAsync(consulta.SoloActivas, ct);
        IReadOnlyList<Dtos.CuentaDto> dtos = lista
            .OrderBy(c => c.Codigo)
            .Select(c => new Dtos.CuentaDto(
                c.Id, c.Codigo, c.Nombre, c.Tipo.ToString(), c.Nivel,
                c.Posteable, c.Descripcion, c.Activa, c.PermiteAsientoManual))
            .ToList()
            .AsReadOnly();
        return Resultado<IReadOnlyList<Dtos.CuentaDto>>.Exitoso(dtos);
    }
}

internal sealed class ListarMapeosContablesHandler(
    IMapeoContableRepositorio mapeos)
    : IManejadorConsulta<ListarMapeosContables, IReadOnlyList<Dtos.MapeoContableDto>>
{
    public async Task<Resultado<IReadOnlyList<Dtos.MapeoContableDto>>> Handle(
        ListarMapeosContables consulta, CancellationToken ct)
    {
        var lista = await mapeos.ListarAsync(ct);
        IReadOnlyList<Dtos.MapeoContableDto> dtos = lista
            .OrderBy(m => m.Operacion)
            .Select(m => new Dtos.MapeoContableDto(
                m.Id, m.ProductoId, m.Operacion,
                m.CuentaDebeCodigo, m.CuentaHaberCodigo, m.Descripcion))
            .ToList()
            .AsReadOnly();
        return Resultado<IReadOnlyList<Dtos.MapeoContableDto>>.Exitoso(dtos);
    }
}

internal sealed class ListarMapeosMediosPagoHandler(
    IMapeoMedioPagoCuentaRepositorio mapeos,
    IMedioPagoRepositorio medios)
    : IManejadorConsulta<ListarMapeosMediosPago, IReadOnlyList<Dtos.MapeoMedioPagoDto>>
{
    public async Task<Resultado<IReadOnlyList<Dtos.MapeoMedioPagoDto>>> Handle(
        ListarMapeosMediosPago consulta, CancellationToken ct)
    {
        var lista = await mapeos.ListarAsync(ct);
        var nombres = (await medios.ListarAsync(false, ct))
            .ToDictionary(m => m.Id, m => m.Nombre);
        IReadOnlyList<Dtos.MapeoMedioPagoDto> dtos = lista
            .OrderBy(m => nombres.GetValueOrDefault(m.MedioPagoId, "-"))
            .Select(m => new Dtos.MapeoMedioPagoDto(
                m.Id, m.MedioPagoId,
                nombres.GetValueOrDefault(m.MedioPagoId, "-"),
                m.CuentaCodigo))
            .ToList()
            .AsReadOnly();
        return Resultado<IReadOnlyList<Dtos.MapeoMedioPagoDto>>.Exitoso(dtos);
    }
}
