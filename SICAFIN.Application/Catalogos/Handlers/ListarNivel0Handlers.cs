using SICAFIN.Application.Common;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Application.Catalogos.Handlers;

internal sealed class ListarMonedasHandler
    : IManejadorConsulta<ListarMonedas, IReadOnlyList<Dtos.MonedaDto>>
{
    private readonly IMonedaRepositorio _monedas;

    public ListarMonedasHandler(IMonedaRepositorio monedas)
    {
        _monedas = monedas;
    }

    public async Task<Resultado<IReadOnlyList<Dtos.MonedaDto>>> Handle(
        ListarMonedas consulta, CancellationToken ct)
    {
        var items = await _monedas.ListarAsync(consulta.SoloActivas, ct);
        return items.Select(CatalogosMapper.ADto).ToList().AsReadOnly();
    }
}

internal sealed class ListarFondosHandler
    : IManejadorConsulta<ListarFondos, IReadOnlyList<Dtos.FondoDto>>
{
    private readonly IFondoRepositorio _fondos;

    public ListarFondosHandler(IFondoRepositorio fondos)
    {
        _fondos = fondos;
    }

    public async Task<Resultado<IReadOnlyList<Dtos.FondoDto>>> Handle(
        ListarFondos consulta, CancellationToken ct)
    {
        var items = await _fondos.ListarAsync(consulta.SoloActivos, ct);
        return items.Select(CatalogosMapper.ADto).ToList().AsReadOnly();
    }
}

internal sealed class ListarGruposImpuestosHandler
    : IManejadorConsulta<ListarGruposImpuestos, IReadOnlyList<Dtos.GrupoImpuestoDto>>
{
    private readonly IGrupoImpuestoRepositorio _grupos;

    public ListarGruposImpuestosHandler(IGrupoImpuestoRepositorio grupos)
    {
        _grupos = grupos;
    }

    public async Task<Resultado<IReadOnlyList<Dtos.GrupoImpuestoDto>>> Handle(
        ListarGruposImpuestos consulta, CancellationToken ct)
    {
        var items = await _grupos.ListarAsync(consulta.SoloActivos, ct);
        return items.Select(CatalogosMapper.ADto).ToList().AsReadOnly();
    }
}

internal sealed class ListarCanastasMoraHandler
    : IManejadorConsulta<ListarCanastasMora, IReadOnlyList<Dtos.CanastaMoraDto>>
{
    private readonly ICanastaMoraRepositorio _canastas;

    public ListarCanastasMoraHandler(ICanastaMoraRepositorio canastas)
    {
        _canastas = canastas;
    }

    public async Task<Resultado<IReadOnlyList<Dtos.CanastaMoraDto>>> Handle(
        ListarCanastasMora consulta, CancellationToken ct)
    {
        var items = await _canastas.ListarAsync(ct);
        return items.Select(CatalogosMapper.ADto).ToList().AsReadOnly();
    }
}

internal sealed class ListarRangosMoraHandler
    : IManejadorConsulta<ListarRangosMora, IReadOnlyList<Dtos.RangoMoraDto>>
{
    private readonly IRangoMoraRepositorio _rangos;

    public ListarRangosMoraHandler(IRangoMoraRepositorio rangos)
    {
        _rangos = rangos;
    }

    public async Task<Resultado<IReadOnlyList<Dtos.RangoMoraDto>>> Handle(
        ListarRangosMora consulta, CancellationToken ct)
    {
        var items = await _rangos.ListarAsync(ct);
        return items.Select(CatalogosMapper.ADto).ToList().AsReadOnly();
    }
}

internal sealed class ObtenerCalendarioHandler
    : IManejadorConsulta<ObtenerCalendario, Dtos.CalendarioDto>
{
    private readonly ICalendarioRepositorio _calendarios;

    public ObtenerCalendarioHandler(ICalendarioRepositorio calendarios)
    {
        _calendarios = calendarios;
    }

    public async Task<Resultado<Dtos.CalendarioDto>> Handle(
        ObtenerCalendario consulta, CancellationToken ct)
    {
        var calendario = await _calendarios.ObtenerUnicoAsync(ct);
        if (calendario is null)
            return DomainError.NotFound("Calendario laboral", "único");

        return CatalogosMapper.ADto(calendario);
    }
}

internal sealed class ListarServiciosExternosHandler
    : IManejadorConsulta<ListarServiciosExternos, IReadOnlyList<Dtos.ServicioExternoDto>>
{
    private readonly IServicioExternoRepositorio _servicios;

    public ListarServiciosExternosHandler(IServicioExternoRepositorio servicios)
    {
        _servicios = servicios;
    }

    public async Task<Resultado<IReadOnlyList<Dtos.ServicioExternoDto>>> Handle(
        ListarServiciosExternos consulta, CancellationToken ct)
    {
        var items = await _servicios.ListarAsync(consulta.SoloHabilitados, ct);
        return items.Select(CatalogosMapper.ADto).ToList().AsReadOnly();
    }
}

internal sealed class ListarProcesosProgramadosHandler
    : IManejadorConsulta<ListarProcesosProgramados, IReadOnlyList<Dtos.ProcesoProgramadoDto>>
{
    private readonly IProcesoProgramadoRepositorio _procesos;

    public ListarProcesosProgramadosHandler(IProcesoProgramadoRepositorio procesos)
    {
        _procesos = procesos;
    }

    public async Task<Resultado<IReadOnlyList<Dtos.ProcesoProgramadoDto>>> Handle(
        ListarProcesosProgramados consulta, CancellationToken ct)
    {
        var items = await _procesos.ListarAsync(consulta.SoloActivos, ct);
        return items.Select(CatalogosMapper.ADto).ToList().AsReadOnly();
    }
}

internal sealed class ListarEjecucionesProcesoHandler
    : IManejadorConsulta<ListarEjecucionesProceso, IReadOnlyList<Dtos.EjecucionProcesoDto>>
{
    private readonly IEjecucionProcesoRepositorio _ejecuciones;

    public ListarEjecucionesProcesoHandler(IEjecucionProcesoRepositorio ejecuciones)
    {
        _ejecuciones = ejecuciones;
    }

    public async Task<Resultado<IReadOnlyList<Dtos.EjecucionProcesoDto>>> Handle(
        ListarEjecucionesProceso consulta, CancellationToken ct)
    {
        var items = await _ejecuciones.ListarPorProcesoAsync(consulta.ProcesoId, consulta.Tope, ct);
        return items.Select(CatalogosMapper.ADto).ToList().AsReadOnly();
    }
}

internal sealed class ListarResumenesAnualesHandler
    : IManejadorConsulta<ListarResumenesAnuales, IReadOnlyList<Dtos.ResumenAnualDto>>
{
    private readonly IResumenAnualRepositorio _resumenes;

    public ListarResumenesAnualesHandler(IResumenAnualRepositorio resumenes)
    {
        _resumenes = resumenes;
    }

    public async Task<Resultado<IReadOnlyList<Dtos.ResumenAnualDto>>> Handle(
        ListarResumenesAnuales consulta, CancellationToken ct)
    {
        var items = await _resumenes.ListarPorAnioAsync(consulta.Anio, ct);
        return items.Select(CatalogosMapper.ADto).ToList().AsReadOnly();
    }
}
