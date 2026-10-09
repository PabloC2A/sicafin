using System.Globalization;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Desktop.Controls.Charts;
using SICAFIN.Domain.Clientes;

namespace SICAFIN.Desktop.ViewModels.Inicio;

/// <summary>
/// Cálculo de presentación del tablero sobre una consulta ya cargada.
/// No navega, consulta servicios ni publica notificaciones de propiedades.
/// Cada llamada produce un resultado independiente de solo lectura.
/// </summary>
internal sealed class TableroInicioCalculado
{
    private readonly IReadOnlyList<ClienteDto> _todosSocios;
    private readonly IReadOnlyList<FilaCarteraDto> _filasMora;
    private readonly IReadOnlyList<MovimientoCajaDto> _movimientosCaja;
    private readonly DateOnly _hoy;
    private readonly bool TieneFlujo;
    private readonly DateTime? Desde;
    private readonly DateTime? Hasta;
    private readonly string PresetSeleccionado;

    private TableroInicioCalculado(IReadOnlyList<ClienteDto> socios, IReadOnlyList<FilaCarteraDto> mora,
        IReadOnlyList<MovimientoCajaDto> movimientos, DateOnly hoy, bool tieneFlujo,
        string preset, DateTime? desde, DateTime? hasta)
    {
        _todosSocios = socios; _filasMora = mora; _movimientosCaja = movimientos;
        _hoy = hoy; TieneFlujo = tieneFlujo; PresetSeleccionado = preset; Desde = desde; Hasta = hasta;
    }

    public static TableroInicioCalculado Calcular(IReadOnlyList<ClienteDto> socios, IReadOnlyList<FilaCarteraDto> mora,
        IReadOnlyList<MovimientoCajaDto> movimientos, DateOnly hoy, bool tieneFlujo,
        string preset, DateTime? desde, DateTime? hasta)
    {
        var resultado = new TableroInicioCalculado(socios, mora, movimientos, hoy, tieneFlujo, preset, desde, hasta);
        resultado.AplicarPeriodo();
        return resultado;
    }

    public string SociosActivos { get; private set; } = "0";
    public string? SociosActivosTendencia { get; private set; }
    public string SociosActivosTendenciaKind { get; private set; } = "neutra";
    public string AltasPeriodo { get; private set; } = "0";
    public string? AltasTendencia { get; private set; }
    public string AltasTendenciaKind { get; private set; } = "neutra";
    public string Pendientes { get; private set; } = "0";
    public string? PendientesTendencia { get; private set; }
    public string PendientesTendenciaKind { get; private set; } = "neutra";
    public string CarteraRiesgo { get; private set; } = "$0";
    public string CarteraRiesgoSub { get; private set; } = "Sin atrasos";
    public string CreditosMora { get; private set; } = "0";
    public string CreditosMoraSub { get; private set; } = "Al día";
    public string DiasMoraProm { get; private set; } = "—";
    public string DiasMoraPromSub { get; private set; } = "Sin atrasos";
    public string SociosEnMora { get; private set; } = "0 %";
    public string SociosEnMoraSub { get; private set; } = "Sin atrasos";
    public DatoGrafico[] PuntosAltas { get; private set; } = [];
    public double MaxAltas { get; private set; } = 1;
    public DatoGrafico[] PuntosFlujo { get; private set; } = [];
    public double MaxFlujo { get; private set; } = 1;
    public string FlujoIngresos { get; private set; } = "$0";
    public string FlujoEgresos { get; private set; } = "$0";
    public string FlujoNeto { get; private set; } = "$0";
    public double MinFlujo { get; private set; }

    private (DateOnly Desde, DateOnly Hasta) RangoEfectivo()
    {
        if (Desde is not null || Hasta is not null)
        {
            return (
                Desde.HasValue ? DateOnly.FromDateTime(Desde.Value) : InicioDatos(),
                Hasta.HasValue ? DateOnly.FromDateTime(Hasta.Value) : _hoy);
        }

        return PresetSeleccionado switch
        {
            "Últimos 30 días" => (_hoy.AddDays(-29), _hoy),
            "Últimos 90 días" => (_hoy.AddDays(-89), _hoy),
            "Año actual" => (new DateOnly(_hoy.Year, 1, 1), _hoy),
            _ => (InicioDatos(), _hoy),
        };
    }

    private DateOnly InicioDatos() => _todosSocios.Count == 0
        ? new DateOnly(_hoy.Year, 1, 1)
        : _todosSocios.Min(s => s.FechaIngreso);

    private void AplicarPeriodo()
    {
        // La dona (composición actual) y las barras de mora (foto sin fecha en
        // el DTO) no dependen del período; aquí van los 8 KPIs del tablero.
        var (desde, hasta) = RangoEfectivo();
        var altas = _todosSocios
            .Where(s => s.FechaIngreso >= desde && s.FechaIngreso <= hasta)
            .ToList();
        var longitud = (hasta.ToDateTime(TimeOnly.MinValue) - desde.ToDateTime(TimeOnly.MinValue)).Days + 1;
        var altasPrevias = 0;
        if (desde.DayNumber > 0)
        {
            var previoHasta = desde.AddDays(-1);
            var previoDesde = DateOnly.FromDayNumber(Math.Max(0, previoHasta.DayNumber - Math.Max(0, longitud - 1)));
            altasPrevias = _todosSocios.Count(s => s.FechaIngreso >= previoDesde && s.FechaIngreso <= previoHasta);
        }

        var activos = _todosSocios.Count(s => s.EstaActivo);
        SociosActivos = activos.ToString("N0", CultureInfo.InvariantCulture);
        (SociosActivosTendencia, SociosActivosTendenciaKind) = altas.Count > 0
            ? ($"+{altas.Count.ToString("N0", CultureInfo.InvariantCulture)} en el período", "buena")
            : ("Sin nuevos socios", "neutra");

        AltasPeriodo = altas.Count.ToString("N0", CultureInfo.InvariantCulture);
        (AltasTendencia, AltasTendenciaKind) = altasPrevias == 0
            ? altas.Count > 0 ? ("Primeros socios", "buena") : ("Sin nuevos socios", "neutra")
            : Porcentaje(altas.Count - altasPrevias, altasPrevias);

        var pendientes = _todosSocios.Count(s => s.Estado == nameof(EstadoCliente.Pendiente));
        var nuevosPendientes = altas.Count(s => s.Estado == nameof(EstadoCliente.Pendiente));
        Pendientes = pendientes.ToString("N0", CultureInfo.InvariantCulture);
        (PendientesTendencia, PendientesTendenciaKind) = nuevosPendientes > 0
            ? ($"+{nuevosPendientes.ToString("N0", CultureInfo.InvariantCulture)} nuevos", "mala")
            : ("Al día", "buena");

        var totalRiesgo = _filasMora.Sum(f => f.TotalAdeudado);
        CarteraRiesgo = $"${totalRiesgo.ToString("N0", CultureInfo.InvariantCulture)}";
        CarteraRiesgoSub = _filasMora.Count == 0
            ? "Sin atrasos"
            : $"{_filasMora.Count.ToString("N0", CultureInfo.InvariantCulture)} créditos atrasados";

        CreditosMora = _filasMora.Count.ToString("N0", CultureInfo.InvariantCulture);
        CreditosMoraSub = _filasMora.Count == 0
            ? "Al día"
            : $"${totalRiesgo.ToString("N0", CultureInfo.InvariantCulture)} en atraso";

        DiasMoraProm = _filasMora.Count == 0
            ? "—"
            : $"{_filasMora.Average(f => f.DiasMora).ToString("N1", CultureInfo.InvariantCulture)} días";
        DiasMoraPromSub = _filasMora.Count == 0
            ? "Sin atrasos"
            : $"Máx. {_filasMora.Max(f => f.DiasMora).ToString("N0", CultureInfo.InvariantCulture)} días";

        var sociosMora = _filasMora.Select(f => f.ClienteId).Distinct().Count();
        SociosEnMora = _todosSocios.Count == 0
            ? "0 %"
            : $"{(100.0 * sociosMora / _todosSocios.Count).ToString("N1", CultureInfo.InvariantCulture)} %";
        SociosEnMoraSub = sociosMora == 0
            ? "Sin atrasos"
            : $"{sociosMora.ToString("N0", CultureInfo.InvariantCulture)} socios";

        ConstruirLineaAltas(desde, hasta);
        ConstruirFlujo(desde, hasta);
    }

    private void ConstruirLineaAltas(DateOnly desde, DateOnly hasta)
    {
        var dias = (hasta.ToDateTime(TimeOnly.MinValue) - desde.ToDateTime(TimeOnly.MinValue)).Days;
        var cubetas = new List<(string Etiqueta, int Total)>();
        if (dias <= 92)
        {
            for (var inicio = desde; inicio <= hasta; inicio = inicio.AddDays(7))
            {
                var fin = inicio.AddDays(6) > hasta ? hasta : inicio.AddDays(6);
                var total = _todosSocios.Count(s => s.FechaIngreso >= inicio && s.FechaIngreso <= fin);
                cubetas.Add(($"{inicio.Day.ToString("00", CultureInfo.InvariantCulture)}/{inicio.Month.ToString("00", CultureInfo.InvariantCulture)}", total));
            }
        }
        else
        {
            var cursor = new DateOnly(desde.Year, desde.Month, 1);
            var ultimo = new DateOnly(hasta.Year, hasta.Month, 1);
            while (cursor <= ultimo)
            {
                var total = _todosSocios.Count(s => s.FechaIngreso.Year == cursor.Year && s.FechaIngreso.Month == cursor.Month);
                cubetas.Add(($"{cursor.Month.ToString("00", CultureInfo.InvariantCulture)}/{(cursor.Year % 100).ToString("00", CultureInfo.InvariantCulture)}", total));
                cursor = cursor.AddMonths(1);
            }
        }

        PuntosAltas = Diezmar(cubetas, cubeta => new DatoGrafico(
            cubeta.Etiqueta,
            cubeta.Total,
            cubeta.Total.ToString("N0", CultureInfo.InvariantCulture),
            "#1B4965"));
        MaxAltas = PuntosAltas.Length == 0 ? 1 : Math.Max(1, PuntosAltas.Max(p => p.Valor));
    }

    private void ConstruirFlujo(DateOnly desde, DateOnly hasta)
    {
        if (!TieneFlujo)
        {
            PuntosFlujo = [];
            return;
        }

        desde = desde < _hoy.AddDays(-364) ? _hoy.AddDays(-364) : desde;

        // Flujo de ventanilla (no del libro: cada asiento cuadra y su neto
        // diario siempre sería cero). Efecto positivo = ingresos, negativo = egresos.
        var movs = _movimientosCaja
            .Where(m => DateOnly.FromDateTime(m.Fecha) >= desde && DateOnly.FromDateTime(m.Fecha) <= hasta)
            .ToList();
        var cubetas = new List<(string Etiqueta, double Neto, decimal Ingresos, decimal Egresos)>();
        for (var dia = desde; dia <= hasta; dia = dia.AddDays(1))
        {
            var delDia = movs.Where(m => DateOnly.FromDateTime(m.Fecha) == dia).ToList();
            var ingresos = delDia.Where(m => m.Efecto > 0).Sum(m => m.Efecto);
            var egresos = delDia.Where(m => m.Efecto < 0).Sum(m => -m.Efecto);
            cubetas.Add(($"{dia.Day.ToString("00", CultureInfo.InvariantCulture)}/{dia.Month.ToString("00", CultureInfo.InvariantCulture)}", (double)(ingresos - egresos), ingresos, egresos));
        }

        var totalIngresos = cubetas.Sum(c => c.Ingresos);
        var totalEgresos = cubetas.Sum(c => c.Egresos);
        FlujoIngresos = $"${totalIngresos.ToString("N0", CultureInfo.InvariantCulture)}";
        FlujoEgresos = $"${totalEgresos.ToString("N0", CultureInfo.InvariantCulture)}";
        FlujoNeto = $"${(totalIngresos - totalEgresos).ToString("N0", CultureInfo.InvariantCulture)}";

        PuntosFlujo = Diezmar(cubetas, cubeta => new DatoGrafico(
            cubeta.Etiqueta,
            cubeta.Neto,
            $"${cubeta.Neto.ToString("N0", CultureInfo.InvariantCulture)}",
            cubeta.Neto >= 0 ? "#2E8B57" : "#B42318"));
        MaxFlujo = PuntosFlujo.Length == 0 ? 1 : PuntosFlujo.Max(p => p.Valor);
        MinFlujo = PuntosFlujo.Length == 0 ? 0 : PuntosFlujo.Min(p => p.Valor);
    }

    private static DatoGrafico[] Diezmar<T>(List<T> cubetas, Func<T, DatoGrafico> proyector)
    {
        // Etiqueta solo cada k cubetas para que el eje no se sature.
        var paso = Math.Max(1, cubetas.Count / 12);
        var resultado = new DatoGrafico[cubetas.Count];
        for (var i = 0; i < cubetas.Count; i++)
        {
            var dato = proyector(cubetas[i]);
            resultado[i] = i % paso == 0 || i == cubetas.Count - 1 ? dato : dato with { Etiqueta = string.Empty };
        }

        return resultado;
    }

    private static (string Texto, string Kind) Porcentaje(int diferencia, int previo)
    {
        var pct = 100.0 * diferencia / previo;
        var signo = pct >= 0 ? "+" : string.Empty;
        return ($"{signo}{pct.ToString("N0", CultureInfo.InvariantCulture)}% vs anterior",
            pct >= 0 ? "buena" : "mala");
    }

    public static (DatoGrafico[] Segmentos, string TotalSocios, DatoGrafico[] Barras, double MaximoMora, string TotalMora)
        CalcularComposicion(IReadOnlyList<ClienteDto> socios, IReadOnlyList<FilaCarteraDto> mora)
    {
        string[] coloresEstado = ["#2E8B57", "#1A73E8", "#D4A017", "#B42318", "#8FA5BC"];
        var gruposSocios = socios.GroupBy(s => s.Estado)
            .OrderByDescending(g => g.Count())
            .ToList();
        var SegmentosSocios = gruposSocios.Select((g, i) => new DatoGrafico(
            g.Key,
            g.Count(),
            g.Count().ToString("N0", CultureInfo.InvariantCulture),
            coloresEstado[i % coloresEstado.Length])).ToArray();
        var TotalSociosTablero = socios.Count.ToString("N0", CultureInfo.InvariantCulture);

        var tramos = mora.GroupBy(f => f.Rango).OrderBy(g => g.Min(f => f.DiasMora)).ToList();
        string[] paletaMora = ["#D4A017", "#B42318", "#1A73E8", "#5DC1B9", "#8FA5BC"];
        var BarrasMora = tramos.Select((g, i) =>
        {
            var suma = g.Sum(f => f.TotalAdeudado);
            return new DatoGrafico(
                g.Key,
                (double)suma,
                $"${suma.ToString("N0", CultureInfo.InvariantCulture)}",
                paletaMora[i % paletaMora.Length]);
        }).ToArray();
        var MaxMora = BarrasMora.Length == 0 ? 1 : BarrasMora.Max(b => b.Valor);
        var totalMora = mora.Sum(f => f.TotalAdeudado);
        var TotalMoraTablero = $"${totalMora.ToString("N0", CultureInfo.InvariantCulture)}";
        return (SegmentosSocios, TotalSociosTablero, BarrasMora, MaxMora, TotalMoraTablero);
    }
}
