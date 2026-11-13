using SICAFIN.Application.Caja.Dtos;

namespace SICAFIN.Desktop.ViewModels.Inicio;

/// <summary>Estimación informativa de continuidad del flujo, sin modificar saldos ni registrar movimientos.</summary>
internal sealed record ProyeccionCajaCalculada(decimal? Saldo, decimal PromedioNetoDiario,
    int DiasConOperaciones, DateOnly Desde, DateOnly Hasta, DateOnly FechaEstimada)
{
    public const int DiasHistorial = 30;
    public const int DiasHorizonte = 7;
    public const int MinimoDiasConOperaciones = 3;

    public static ProyeccionCajaCalculada Calcular(TurnoCajaDto actual, IReadOnlyList<TurnoCajaDto> turnos, DateOnly hoy)
    {
        var desde = hoy.AddDays(-DiasHistorial);
        var hasta = hoy.AddDays(-1);
        var movimientos = turnos.Where(t => t.CajaId == actual.CajaId).DistinctBy(t => t.Id)
            .SelectMany(t => t.Movimientos)
            .Where(m => m.Tipo is "Entrada" or "Salida")
            .Where(m => m.FechaValor >= desde && m.FechaValor <= hasta)
            .ToArray();
        var dias = movimientos.Select(m => m.FechaValor).Distinct().Count();
        // El denominador incluye los días sin operaciones. El fondo inicial no es un ingreso operativo.
        var promedio = movimientos.Sum(m => m.Tipo == "Salida" ? -m.Monto : m.Monto) / DiasHistorial;
        return new(actual.EstaAbierto && dias >= MinimoDiasConOperaciones
                ? decimal.Round(actual.SaldoSistema + promedio * DiasHorizonte, 2, MidpointRounding.AwayFromZero) : null,
            promedio, dias, desde, hasta, hoy.AddDays(DiasHorizonte));
    }
}
