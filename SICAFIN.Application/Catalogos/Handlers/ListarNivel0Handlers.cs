using SICAFIN.Application.Common;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Application.Catalogos.Handlers;

internal sealed class ListarMonedasHandler(IMonedaRepositorio monedas)
    : IManejadorConsulta<ListarMonedas, IReadOnlyList<Dtos.MonedaDto>>
{
    public async Task<Resultado<IReadOnlyList<Dtos.MonedaDto>>> Handle(
        ListarMonedas consulta, CancellationToken ct)
    {
        var items = await monedas.ListarAsync(consulta.SoloActivas, ct);
        return items.Select(CatalogosMapper.ADto).ToList().AsReadOnly();
    }
}

internal sealed class ListarFondosHandler(IFondoRepositorio fondos)
    : IManejadorConsulta<ListarFondos, IReadOnlyList<Dtos.FondoDto>>
{
    public async Task<Resultado<IReadOnlyList<Dtos.FondoDto>>> Handle(
        ListarFondos consulta, CancellationToken ct)
    {
        var items = await fondos.ListarAsync(consulta.SoloActivos, ct);
        return items.Select(CatalogosMapper.ADto).ToList().AsReadOnly();
    }
}

internal sealed class ListarGruposImpuestosHandler(IGrupoImpuestoRepositorio grupos)
    : IManejadorConsulta<ListarGruposImpuestos, IReadOnlyList<Dtos.GrupoImpuestoDto>>
{
    public async Task<Resultado<IReadOnlyList<Dtos.GrupoImpuestoDto>>> Handle(
        ListarGruposImpuestos consulta, CancellationToken ct)
    {
        var items = await grupos.ListarAsync(consulta.SoloActivos, ct);
        return items.Select(CatalogosMapper.ADto).ToList().AsReadOnly();
    }
}

internal sealed class ListarCanastasMoraHandler(ICanastaMoraRepositorio canastas)
    : IManejadorConsulta<ListarCanastasMora, IReadOnlyList<Dtos.CanastaMoraDto>>
{
    public async Task<Resultado<IReadOnlyList<Dtos.CanastaMoraDto>>> Handle(
        ListarCanastasMora consulta, CancellationToken ct)
    {
        var items = await canastas.ListarAsync(ct);
        return items.Select(CatalogosMapper.ADto).ToList().AsReadOnly();
    }
}

internal sealed class ListarRangosMoraHandler(IRangoMoraRepositorio rangos)
    : IManejadorConsulta<ListarRangosMora, IReadOnlyList<Dtos.RangoMoraDto>>
{
    public async Task<Resultado<IReadOnlyList<Dtos.RangoMoraDto>>> Handle(
        ListarRangosMora consulta, CancellationToken ct)
    {
        var items = await rangos.ListarAsync(ct);
        return items.Select(CatalogosMapper.ADto).ToList().AsReadOnly();
    }
}

internal sealed class ObtenerCalendarioHandler(ICalendarioRepositorio calendarios)
    : IManejadorConsulta<ObtenerCalendario, Dtos.CalendarioDto>
{
    public async Task<Resultado<Dtos.CalendarioDto>> Handle(
        ObtenerCalendario consulta, CancellationToken ct)
    {
        var calendario = await calendarios.ObtenerUnicoAsync(ct);
        if (calendario is null)
            return DomainError.NotFound("Calendario laboral", "único");

        return CatalogosMapper.ADto(calendario);
    }
}

internal sealed class ListarServiciosExternosHandler(IServicioExternoRepositorio servicios)
    : IManejadorConsulta<ListarServiciosExternos, IReadOnlyList<Dtos.ServicioExternoDto>>
{
    public async Task<Resultado<IReadOnlyList<Dtos.ServicioExternoDto>>> Handle(
        ListarServiciosExternos consulta, CancellationToken ct)
    {
        var items = await servicios.ListarAsync(consulta.SoloHabilitados, ct);
        return items.Select(CatalogosMapper.ADto).ToList().AsReadOnly();
    }
}

internal sealed class ListarProcesosProgramadosHandler(IProcesoProgramadoRepositorio procesos)
    : IManejadorConsulta<ListarProcesosProgramados, IReadOnlyList<Dtos.ProcesoProgramadoDto>>
{
    public async Task<Resultado<IReadOnlyList<Dtos.ProcesoProgramadoDto>>> Handle(
        ListarProcesosProgramados consulta, CancellationToken ct)
    {
        var items = await procesos.ListarAsync(consulta.SoloActivos, ct);
        return items.Select(CatalogosMapper.ADto).ToList().AsReadOnly();
    }
}

internal sealed class ListarEjecucionesProcesoHandler(IEjecucionProcesoRepositorio ejecuciones)
    : IManejadorConsulta<ListarEjecucionesProceso, IReadOnlyList<Dtos.EjecucionProcesoDto>>
{
    public async Task<Resultado<IReadOnlyList<Dtos.EjecucionProcesoDto>>> Handle(
        ListarEjecucionesProceso consulta, CancellationToken ct)
    {
        var items = await ejecuciones.ListarPorProcesoAsync(consulta.ProcesoId, consulta.Tope, ct);
        return items.Select(CatalogosMapper.ADto).ToList().AsReadOnly();
    }
}

internal sealed class ListarResumenesAnualesHandler(IResumenAnualRepositorio resumenes)
    : IManejadorConsulta<ListarResumenesAnuales, IReadOnlyList<Dtos.ResumenAnualDto>>
{
    public async Task<Resultado<IReadOnlyList<Dtos.ResumenAnualDto>>> Handle(
        ListarResumenesAnuales consulta, CancellationToken ct)
    {
        var items = await resumenes.ListarPorAnioAsync(consulta.Anio, ct);
        return items.Select(CatalogosMapper.ADto).ToList().AsReadOnly();
    }
}
