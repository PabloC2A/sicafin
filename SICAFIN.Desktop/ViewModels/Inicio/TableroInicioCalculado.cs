using System.Globalization;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Application.Inicio;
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
    private readonly IReadOnlyList<GrupoSociosInicioDto> _socios;
    private readonly IReadOnlyList<FilaCarteraDto> _filasMora;
    private readonly IReadOnlyDictionary<DateOnly, (decimal Ingresos, decimal Egresos)> _flujoPorDia;
    private readonly DateOnly _hoy;
    private readonly bool TieneFlujo;
    private readonly DateTime? Desde;
    private readonly DateTime? Hasta;
    private readonly string PresetSeleccionado;

    private TableroInicioCalculado(IReadOnlyList<GrupoSociosInicioDto> socios, IReadOnlyList<FilaCarteraDto> mora,
        IReadOnlyDictionary<DateOnly, (decimal Ingresos, decimal Egresos)> flujoPorDia, DateOnly hoy, bool tieneFlujo,
        string preset, DateTime? desde, DateTime? hasta)
    {
        _socios = socios; _filasMora = mora; _flujoPorDia = flujoPorDia;
        _hoy = hoy; TieneFlujo = tieneFlujo; PresetSeleccionado = preset; Desde = desde; Hasta = hasta;
    }

    public static TableroInicioCalculado Calcular(IReadOnlyList<GrupoSociosInicioDto> socios, IReadOnlyList<FilaCarteraDto> mora,
        IReadOnlyDictionary<DateOnly, (decimal Ingresos, decimal Egresos)> flujoPorDia, DateOnly hoy, bool tieneFlujo,
        string preset, DateTime? desde, DateTime? hasta)
    {
        var resultado = new TableroInicioCalculado(socios, mora, flujoPorDia, hoy, tieneFlujo, preset, desde, hasta);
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
    public PuntoFlujoComparativo[] FlujoComparativo { get; private set; } = [];
    public string AgrupacionFlujo { get; private set; } = "";
    public bool HayCoberturaFlujo { get; private set; }
    public string NotaCoberturaFlujo { get; private set; } = "Información de caja no disponible.";
    public string PeriodoDatosFlujo { get; private set; } = string.Empty;
    public string FlujoIngresos { get; private set; } = "$0";
    public string FlujoEgresos { get; private set; } = "$0";
    public string FlujoNeto { get; private set; } = "$0";
    public string PeriodoAplicado { get; private set; } = string.Empty;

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
            "Todo" => (InicioHistoricoDisponible(), _hoy),
            _ => (InicioDatos(), _hoy),
        };
    }

    private DateOnly InicioDatos() => _socios.Count == 0
        ? new DateOnly(_hoy.Year, 1, 1)
        : _socios.Min(s => s.FechaIngreso);

    private DateOnly InicioHistoricoDisponible()
    {
        var inicioSocios = InicioDatos();
        if (!TieneFlujo || _flujoPorDia.Count == 0) return inicioSocios;
        var inicioCaja = _flujoPorDia.Keys.Min();
        if (_socios.Count == 0) return inicioCaja;
        return inicioSocios < inicioCaja ? inicioSocios : inicioCaja;
    }

    private void AplicarPeriodo()
    {
        // La dona (composición actual) y las barras de mora (foto sin fecha en
        // el DTO) no dependen del período; aquí van los 8 KPIs del tablero.
        var (desde, hasta) = RangoEfectivo();
        PeriodoAplicado = desde <= hasta
            ? FormattableString.Invariant($"Período aplicado: {desde:dd/MM/yyyy} – {hasta:dd/MM/yyyy}")
            : "Revise las fechas del período seleccionado.";
        var altas = _socios.Where(s => s.FechaIngreso >= desde && s.FechaIngreso <= hasta).ToArray();
        var totalAltas = altas.Sum(s => s.Cantidad);
        var longitud = hasta.DayNumber - desde.DayNumber + 1;
        var altasPrevias = 0;
        if (desde.DayNumber > 0)
        {
            var previoHasta = desde.AddDays(-1);
            var previoDesde = DateOnly.FromDayNumber(Math.Max(0, previoHasta.DayNumber - Math.Max(0, longitud - 1)));
            altasPrevias = _socios.Where(s => s.FechaIngreso >= previoDesde && s.FechaIngreso <= previoHasta).Sum(s => s.Cantidad);
        }

        var activos = _socios.Where(s => s.Estado == EstadoCliente.Activo).Sum(s => s.Cantidad);
        SociosActivos = activos.ToString("N0", CultureInfo.InvariantCulture);
        var altasActivas = altas.Where(s => s.Estado == EstadoCliente.Activo).Sum(s => s.Cantidad);
        (SociosActivosTendencia, SociosActivosTendenciaKind) = altasActivas > 0
            ? ($"Altas activas: {altasActivas.ToString("N0", CultureInfo.InvariantCulture)}", "buena")
            : ("Sin altas activas en el período", "neutra");

        AltasPeriodo = totalAltas.ToString("N0", CultureInfo.InvariantCulture);
        (AltasTendencia, AltasTendenciaKind) = altasPrevias == 0
            ? totalAltas > 0 ? ("Sin altas en el período anterior", "buena") : ("Sin nuevos socios", "neutra")
            : Porcentaje(totalAltas - altasPrevias, altasPrevias);

        var pendientes = _socios.Where(s => s.Estado == EstadoCliente.Pendiente).Sum(s => s.Cantidad);
        var nuevosPendientes = altas.Where(s => s.Estado == EstadoCliente.Pendiente).Sum(s => s.Cantidad);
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
        var totalSocios = _socios.Sum(s => s.Cantidad);
        SociosEnMora = totalSocios == 0
            ? "0 %"
            : $"{(100.0 * sociosMora / totalSocios).ToString("N1", CultureInfo.InvariantCulture)} %";
        SociosEnMoraSub = sociosMora == 0
            ? "Sin atrasos"
            : $"{sociosMora.ToString("N0", CultureInfo.InvariantCulture)} socios";

        ConstruirLineaAltas(desde, hasta, altas);
        ConstruirFlujo(desde, hasta);
    }

    private void ConstruirLineaAltas(DateOnly desde, DateOnly hasta, IReadOnlyList<GrupoSociosInicioDto> altas)
    {
        const int maximoPuntos = 120;
        var dias = hasta.DayNumber - desde.DayNumber;
        if (dias < 0) return;

        var semanal = dias <= 92;
        static int NumeroMes(DateOnly fecha) => fecha.Year * 12 + fecha.Month - 1;
        var meses = NumeroMes(hasta) - NumeroMes(desde) + 1;
        var mesesPorPunto = (meses + maximoPuntos - 1) / maximoPuntos;
        var cantidades = new int[semanal ? dias / 7 + 1 : (meses + mesesPorPunto - 1) / mesesPorPunto];
        foreach (var grupo in altas)
        {
            var indice = semanal ? (grupo.FechaIngreso.DayNumber - desde.DayNumber) / 7
                : (NumeroMes(grupo.FechaIngreso) - NumeroMes(desde)) / mesesPorPunto;
            cantidades[indice] += grupo.Cantidad;
        }

        var primerMes = new DateOnly(desde.Year, desde.Month, 1);
        PuntosAltas = cantidades.Select((cantidad, indice) =>
        {
            var fecha = semanal ? desde.AddDays(indice * 7) : primerMes.AddMonths(indice * mesesPorPunto);
            var etiqueta = fecha.ToString(semanal ? "dd/MM" : "MM/yy", CultureInfo.InvariantCulture);
            var final = indice == cantidades.Length - 1 ? hasta
                : semanal ? fecha.AddDays(6) : fecha.AddMonths(mesesPorPunto).AddDays(-1);
            return new DatoGrafico(etiqueta, cantidad, cantidad.ToString("N0", CultureInfo.InvariantCulture), "#1B4965")
            {
                Detalle = FormatearIntervalo(fecha < desde ? desde : fecha, final)
            };
        }).ToArray();
        MaxAltas = Math.Max(1, cantidades.Max());
    }

    private void ConstruirFlujo(DateOnly desde, DateOnly hasta)
    {
        if (!TieneFlujo) return;

        var limiteDisponible = _hoy.AddDays(-364);
        if (desde > hasta || hasta < limiteDisponible || desde > _hoy)
        {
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
        PeriodoDatosFlujo = FormatearIntervalo(desde, hasta);

        var cubetas = new List<(DateOnly Fecha, decimal Ingresos, decimal Egresos)>();
        for (var dia = desde; dia <= hasta; dia = dia.AddDays(1))
        {
            var (ingresos, egresos) = _flujoPorDia.GetValueOrDefault(dia);
            cubetas.Add((dia, ingresos, egresos));
        }

        var totalIngresos = cubetas.Sum(c => c.Ingresos);
        var totalEgresos = cubetas.Sum(c => c.Egresos);
        FlujoIngresos = $"${totalIngresos.ToString("N2", CultureInfo.InvariantCulture)}";
        FlujoEgresos = $"${totalEgresos.ToString("N2", CultureInfo.InvariantCulture)}";
        FlujoNeto = $"${(totalIngresos - totalEgresos).ToString("N2", CultureInfo.InvariantCulture)}";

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
                : cubetas.Count <= 93 ? FormattableString.Invariant($"{primero:dd/MM}–{ultimo:dd/MM}")
                : primero.ToString("MM/yy", CultureInfo.InvariantCulture);
            return new PuntoFlujoComparativo(etiqueta, g.Sum(x => x.Ingresos), g.Sum(x => x.Egresos))
            {
                PeriodoDetalle = FormatearIntervalo(primero, ultimo)
            };
        }).ToArray();
    }

    private static string FormatearIntervalo(DateOnly desde, DateOnly hasta) =>
        desde == hasta ? FormattableString.Invariant($"{desde:dd/MM/yyyy}")
            : FormattableString.Invariant($"{desde:dd/MM/yyyy} – {hasta:dd/MM/yyyy}");

    private static (string Texto, string Kind) Porcentaje(int diferencia, int previo)
    {
        var pct = 100.0 * diferencia / previo;
        var signo = pct >= 0 ? "+" : string.Empty;
        return ($"{signo}{pct.ToString("N0", CultureInfo.InvariantCulture)}% vs anterior",
            pct >= 0 ? "buena" : "mala");
    }

    public static (DatoGrafico[] Segmentos, string TotalSocios, DatoGrafico[] Barras, double MaximoMora, string TotalMora)
        CalcularComposicion(IReadOnlyList<GrupoSociosInicioDto> socios, IReadOnlyList<FilaCarteraDto> mora)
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
        var totalSocios = socios.Sum(s => s.Cantidad);
        var gruposSocios = socios.GroupBy(s => s.Estado)
            .Select(g => (Estado: g.Key.ToString(), Cantidad: g.Sum(s => s.Cantidad)))
            .OrderByDescending(g => g.Cantidad);
        var SegmentosSocios = gruposSocios.Select(g => new DatoGrafico(
            g.Estado, g.Cantidad, g.Cantidad.ToString("N0", CultureInfo.InvariantCulture),
            ColorEstado(g.Estado))
        {
            Detalle = $"{(100.0 * g.Cantidad / totalSocios).ToString("N1", CultureInfo.InvariantCulture)} %",
        }).ToArray();
        var TotalSociosTablero = totalSocios.ToString("N0", CultureInfo.InvariantCulture);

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
