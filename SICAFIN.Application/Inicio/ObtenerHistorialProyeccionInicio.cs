using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Application.Inicio;

[RequierePermiso(Permisos.AhorrosOperar)]
public sealed record ObtenerHistorialProyeccionInicio(Guid TurnoId)
    : IConsulta<IReadOnlyList<FlujoDiarioInicioDto>>
{
    public const int DiasHistorial = 30;
}

public sealed record FlujoDiarioInicioDto(DateOnly Fecha, decimal Neto);

internal sealed class ObtenerHistorialProyeccionInicioHandler(
    ITurnoCajaRepositorio turnos, IUsuarioActual usuario, IFechaOperativa fecha)
    : IManejadorConsulta<ObtenerHistorialProyeccionInicio, IReadOnlyList<FlujoDiarioInicioDto>>
{
    public async Task<Resultado<IReadOnlyList<FlujoDiarioInicioDto>>> Handle(
        ObtenerHistorialProyeccionInicio request, CancellationToken ct)
    {
        var actual = await turnos.ObtenerPorIdAsync(request.TurnoId, ct);
        if (actual is null || actual.Estado != EstadoTurno.Abierto || !actual.PerteneceA(usuario.Codigo))
            return DomainError.Forbidden("El turno debe estar abierto y pertenecer al operador.");

        var hoy = fecha.Hoy;
        var desde = hoy.AddDays(-ObtenerHistorialProyeccionInicio.DiasHistorial);
        var historial = await turnos.ListarAsync(cajaId: actual.CajaId, ct: ct);
        var dias = historial.Where(t => t.CajaId == actual.CajaId).DistinctBy(t => t.Id)
            .SelectMany(t => t.Movimientos)
            .Where(m => m.FechaValor >= desde && m.FechaValor < hoy
                && m.Tipo is TipoMovimientoCaja.Entrada or TipoMovimientoCaja.Salida)
            .GroupBy(m => m.FechaValor)
            .Select(g => new FlujoDiarioInicioDto(g.Key,
                g.Sum(m => m.Tipo == TipoMovimientoCaja.Salida ? -m.Monto : m.Monto)))
            .OrderBy(d => d.Fecha)
            .ToArray();
        return Resultado<IReadOnlyList<FlujoDiarioInicioDto>>.Exitoso(dias);
    }
}
