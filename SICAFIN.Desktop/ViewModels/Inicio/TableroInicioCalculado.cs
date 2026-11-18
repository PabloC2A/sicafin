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
    public PuntoFlujoComparativo[] FlujoComparativo { get; private set; } = [];
    public string AgrupacionFlujo { get; private set; } = "";
    public bool HayCoberturaFlujo { get; private set; }
    public string NotaCoberturaFlujo { get; private set; } = "Información de caja no disponible.";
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
        var altasActivas = altas.Count(s => s.EstaActivo);
        (SociosActivosTendencia, SociosActivosTendenciaKind) = altasActivas > 0
            ? ($"Altas activas: {altasActivas.ToString("N0", CultureInfo.InvariantCulture)}", "buena")
            : ("Sin altas activas en el período", "neutra");

        AltasPeriodo = altas.Count.ToString("N0", CultureInfo.InvariantCulture);
        (AltasTendencia, AltasTendenciaKind) = altasPrevias == 0
            ? altas.Count > 0 ? ("Sin altas en el período anterior", "buena") : ("Sin nuevos socios", "neutra")
            : Porcentaje(altas.Count - altasPrevias, altasPrevias);

        var pendientes = _todosSocios.Count(s => s.Estado == nameof(EstadoCliente.Pendiente));
        var nuevosPendientes = altas.Count(s => s.Estado == nameof(EstadoCliente.Pendiente));
        Pendientes = pendientes.ToString("N0", CultureInfo.InvariantCulture);
        (PendientesTendencia, PendientesTendenciaKind) = nuevosPendientes > 0
            ? ($"+{nuevosPendientes.ToString("N0", CultureInfo.InvariantCulture)} nuevos", "mala")
            : pendientes > 0 ? ("Sin nuevas en el período", "neutra") : ("Al día", "buena");

        var totalRiesgo = _filasMora.Sum(f => f.TotalAdeudado);
        CarteraRiesgo = $"${totalRiesgo.ToString("N2", CultureInfo.InvariantCulture)}";
        CarteraRiesgoSub = _filasMora.Count == 0
            ? "Sin atrasos"
            : $"{_filasMora.Count.ToString("N0", CultureInfo.InvariantCulture)} créditos atrasados";

        CreditosMora = _filasMora.Count.ToString("N0", CultureInfo.InvariantCulture);
        CreditosMoraSub = _filasMora.Count == 0
            ? "Al día"
            : $"${totalRiesgo.ToString("N2", CultureInfo.InvariantCulture)} en créditos con atraso";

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
                var total = _todosSocios.Count(s => s.FechaIngreso >= desde && s.FechaIngreso <= hasta
                    && s.FechaIngreso.Year == cursor.Year && s.FechaIngreso.Month == cursor.Month);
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
            FlujoComparativo = [];
            return;
        }

        var limiteDisponible = _hoy.AddDays(-364);
        if (desde > hasta || hasta < limiteDisponible || desde > _hoy)
        {
            PuntosFlujo = [];
            FlujoComparativo = [];
            NotaCoberturaFlujo = desde > hasta ? "Revise las fechas del período seleccionado."
                : "No hay movimientos de caja disponibles para ese período. Se consultan los últimos 365 días hasta hoy.";
            return;
        }
        HayCoberturaFlujo = true;
        var inicioParcial = desde < limiteDisponible;
        var finParcial = hasta > _hoy;
        NotaCoberturaFlujo = inicioParcial && finParcial
            ? FormattableString.Invariant($"Período parcial: movimientos disponibles del {limiteDisponible:dd/MM/yyyy} al {_hoy:dd/MM/yyyy}.")
            : inicioParcial ? FormattableString.Invariant($"Período parcial: movimientos disponibles desde {limiteDisponible:dd/MM/yyyy}.")
            : finParcial ? FormattableString.Invariant($"Período parcial: movimientos disponibles hasta {_hoy:dd/MM/yyyy}.")
            : "Movimientos de caja disponibles para los últimos 365 días.";
        desde = desde < limiteDisponible ? limiteDisponible : desde;
        hasta = hasta > _hoy ? _hoy : hasta;

        // Flujo de ventanilla (no del libro: cada asiento cuadra y su neto
        // diario siempre sería cero). Efecto positivo = ingresos, negativo = egresos.
        var movsPorDia = _movimientosCaja
            .Where(m => DateOnly.FromDateTime(m.Fecha) >= desde && DateOnly.FromDateTime(m.Fecha) <= hasta)
            .GroupBy(m => DateOnly.FromDateTime(m.Fecha))
            .ToDictionary(g => g.Key, g => (
                Ingresos: g.Where(m => m.Efecto > 0).Sum(m => m.Efecto),
                Egresos: g.Where(m => m.Efecto < 0).Sum(m => -m.Efecto)));
        var cubetas = new List<(DateOnly Fecha, string Etiqueta, double Neto, decimal Ingresos, decimal Egresos)>();
        for (var dia = desde; dia <= hasta; dia = dia.AddDays(1))
        {
            var (ingresos, egresos) = movsPorDia.GetValueOrDefault(dia);
            cubetas.Add((dia, $"{dia.Day.ToString("00", CultureInfo.InvariantCulture)}/{dia.Month.ToString("00", CultureInfo.InvariantCulture)}", (double)(ingresos - egresos), ingresos, egresos));
        }

        var totalIngresos = cubetas.Sum(c => c.Ingresos);
        var totalEgresos = cubetas.Sum(c => c.Egresos);
        FlujoIngresos = $"${totalIngresos.ToString("N2", CultureInfo.InvariantCulture)}";
        FlujoEgresos = $"${totalEgresos.ToString("N2", CultureInfo.InvariantCulture)}";
        FlujoNeto = $"${(totalIngresos - totalEgresos).ToString("N2", CultureInfo.InvariantCulture)}";

        PuntosFlujo = Diezmar(cubetas, cubeta => new DatoGrafico(
            cubeta.Etiqueta,
            cubeta.Neto,
            $"${cubeta.Neto.ToString("N2", CultureInfo.InvariantCulture)}",
            cubeta.Neto >= 0 ? "#2E8B57" : "#B42318"));
        MaxFlujo = PuntosFlujo.Length == 0 ? 1 : PuntosFlujo.Max(p => p.Valor);
        MinFlujo = PuntosFlujo.Length == 0 ? 0 : PuntosFlujo.Min(p => p.Valor);

        // Para que barras y etiquetas sigan siendo legibles en periodos largos,
        // agrupar solo la presentación; los movimientos y totales no cambian.
        var grupos = cubetas.Select((c, i) => new { c.Fecha, c.Ingresos, c.Egresos, Indice = i })
            .GroupBy(c => cubetas.Count <= 31 ? c.Indice
                : cubetas.Count <= 93 ? c.Indice / 7
                : (c.Fecha.Year * 12) + c.Fecha.Month);
        AgrupacionFlujo = cubetas.Count <= 31 ? "Agrupación diaria" : cubetas.Count <= 93 ? "Agrupación semanal" : "Agrupación mensual";
        FlujoComparativo = grupos.Select(g =>
        {
            var primero = g.First().Fecha;
            var ultimo = g.Last().Fecha;
            var etiqueta = cubetas.Count <= 31 ? primero.ToString("dd/MM", CultureInfo.InvariantCulture)
                : cubetas.Count <= 93 ? $"{primero:dd/MM}–{ultimo:dd/MM}"
                : primero.ToString("MM/yy", CultureInfo.InvariantCulture);
            return new PuntoFlujoComparativo(etiqueta, g.Sum(x => x.Ingresos), g.Sum(x => x.Egresos));
        }).ToArray();
    }

    private static DatoGrafico[] Diezmar<T>(List<T> cubetas, Func<T, DatoGrafico> proyector)
    {
        // Conservar cada fecha para las ayudas emergentes; el renderizador
        // evita superponer las etiquetas visibles del eje según el ancho real.
        return cubetas.Select(proyector).ToArray();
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
        // Colores estables por estado, independientes del orden y cantidad de socios.
        static string ColorEstado(string estado) => estado switch
        {
            nameof(SICAFIN.Domain.Clientes.EstadoCliente.Activo) => "#2E8B57",
            nameof(SICAFIN.Domain.Clientes.EstadoCliente.Pendiente) => "#1B4965",
            nameof(SICAFIN.Domain.Clientes.EstadoCliente.Cerrado) => "#8FA5BC",
            nameof(SICAFIN.Domain.Clientes.EstadoCliente.Suspendido) => "#D4A017",
            nameof(SICAFIN.Domain.Clientes.EstadoCliente.Rechazado) => "#B42318",
            nameof(SICAFIN.Domain.Clientes.EstadoCliente.Retirado) => "#5DC1B9",
            _ => "#8FA5BC",
        };
        var gruposSocios = socios.GroupBy(s => s.Estado)
            .OrderByDescending(g => g.Count())
            .ToList();
        var SegmentosSocios = gruposSocios.Select((g, i) => new DatoGrafico(
            g.Key,
            g.Count(),
            g.Count().ToString("N0", CultureInfo.InvariantCulture),
            ColorEstado(g.Key))
        {
            Detalle = $"{(socios.Count == 0 ? 0 : 100.0 * g.Count() / socios.Count).ToString("N1", CultureInfo.InvariantCulture)} %",
        }).ToArray();
        var TotalSociosTablero = socios.Count.ToString("N0", CultureInfo.InvariantCulture);

        // Agrupación analítica por días reales; no reemplaza ni modifica la
        // clasificación de cobranza guardada por el proceso de mora.
        var tramos = new[]
        {
            (Min: 1, Max: 7, Texto: "1–7 días", Color: "#5DC1B9"),
            (Min: 8, Max: 30, Texto: "8–30 días", Color: "#1B4965"),
            (Min: 31, Max: 60, Texto: "31–60 días", Color: "#D4A017"),
            (Min: 61, Max: 90, Texto: "61–90 días", Color: "#B42318"),
            (Min: 91, Max: int.MaxValue, Texto: "Más de 90 días", Color: "#8FA5BC"),
        };
        var totalMora = mora.Sum(f => f.TotalAdeudado);
        var BarrasMora = mora.Count == 0 ? [] : tramos.Select(t =>
        {
            var filas = mora.Where(f => f.DiasMora >= t.Min && f.DiasMora <= t.Max).ToArray();
            var suma = filas.Sum(f => f.TotalAdeudado);
            var porcentaje = totalMora > 0 ? 100m * suma / totalMora : 0;
            return new DatoGrafico(t.Texto, (double)suma,
                $"${suma.ToString("N2", CultureInfo.InvariantCulture)}", t.Color)
            {
                Detalle = $"{filas.Length} {(filas.Length == 1 ? "crédito" : "créditos")} · {porcentaje.ToString("N1", CultureInfo.InvariantCulture)} %",
                Cantidad = filas.Length,
                Porcentaje = (double)porcentaje,
                TextoPorcentaje = $"{porcentaje.ToString("N1", CultureInfo.InvariantCulture)} %",
            };
        }).ToArray();
        var MaxMora = Math.Max(1, (double)totalMora);
        var TotalMoraTablero = $"${totalMora.ToString("N2", CultureInfo.InvariantCulture)}";
        return (SegmentosSocios, TotalSociosTablero, BarrasMora, MaxMora, TotalMoraTablero);
    }
}
