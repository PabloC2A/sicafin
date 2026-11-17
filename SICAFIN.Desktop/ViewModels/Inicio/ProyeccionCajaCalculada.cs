using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Inicio;

namespace SICAFIN.Desktop.ViewModels.Inicio;

/// <summary>Estimación informativa de continuidad del flujo, sin modificar saldos ni registrar movimientos.</summary>
internal sealed record ProyeccionCajaCalculada(decimal? Saldo, decimal PromedioNetoDiario,
    int DiasConOperaciones, DateOnly Desde, DateOnly Hasta, DateOnly FechaEstimada)
{
    public const int DiasHistorial = ObtenerHistorialProyeccionInicio.DiasHistorial;
    public const int DiasHorizonte = 7;
    public const int MinimoDiasConOperaciones = 3;

    public static ProyeccionCajaCalculada Calcular(TurnoCajaDto actual, IReadOnlyList<FlujoDiarioInicioDto> historial, DateOnly hoy)
    {
        var desde = hoy.AddDays(-DiasHistorial);
        var hasta = hoy.AddDays(-1);
        var movimientos = historial.Where(d => d.Fecha >= desde && d.Fecha <= hasta).ToArray();
        var dias = movimientos.Length;
        // El denominador incluye los días sin operaciones.
        var promedio = movimientos.Sum(d => d.Neto) / DiasHistorial;
        return new(actual.EstaAbierto && dias >= MinimoDiasConOperaciones
                ? decimal.Round(actual.SaldoSistema + promedio * DiasHorizonte, 2, MidpointRounding.AwayFromZero) : null,
            promedio, dias, desde, hasta, hoy.AddDays(DiasHorizonte));
    }
}
