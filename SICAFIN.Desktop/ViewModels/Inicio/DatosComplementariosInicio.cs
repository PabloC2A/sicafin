using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using SICAFIN.Application.Inicio;
using SICAFIN.Desktop.Controls.Charts;

namespace SICAFIN.Desktop.ViewModels.Inicio;

/// <summary>Presentación de la foto institucional; no depende del filtro de altas y caja.</summary>
public sealed partial class DatosComplementariosInicio : ObservableObject
{
    [ObservableProperty] private string _ahorroTotal = "—";
    [ObservableProperty] private string _detalleAhorro = "Información no disponible";
    [ObservableProperty] private string _carteraTotal = "—";
    [ObservableProperty] private string _detalleCartera = "Información no disponible";
    [ObservableProperty] private string _totalCreditos = "—";
    [ObservableProperty] private string _porcentajeRecuperacion = "—";
    [ObservableProperty] private string _saldoProyectado = "Sin estimación";
    [ObservableProperty] private string _detalleProyeccion = "Abra un turno y actualice Inicio para calcular la estimación.";
    [ObservableProperty] private string _saldoBaseProyeccion = "Sin turno abierto";
    [ObservableProperty] private string _estadoConsulta = "Cargando resumen financiero…";
    [ObservableProperty] private bool _mostrarMayoresAhorros;
    [ObservableProperty] private string _mensajeMayoresAhorros = string.Empty;
    [ObservableProperty] private string _mensajeVacio = "Cargando información…";
    [ObservableProperty] private string _capitalRecuperado = "—";
    [ObservableProperty] private string _capitalPendiente = "—";
    [ObservableProperty] private string _capitalDesembolsadoMes = "—";
    [ObservableProperty] private double _maxDesembolsos = 1;
    [ObservableProperty] private double _maxCapitalProducto = 1;
    [ObservableProperty] private DatoGrafico[] _capitalPorProducto = [];
    [ObservableProperty] private DatoGrafico[] _desembolsos = [];

    public ObservableCollection<DatoGrafico> ComposicionCartera { get; } = [];
    public ObservableCollection<DatoGrafico> RecuperacionCartera { get; } = [];
    public ObservableCollection<SocioMayorAhorroInicio> MayoresAhorros { get; } = [];
    public ObservableCollection<DatoGrafico> CalidadCapital { get; } = [];
    public bool HayComposicionCartera => ComposicionCartera.Count > 0;
    public bool HayRecuperacion => RecuperacionCartera.Count > 0;
    public bool HayMayoresAhorros => MayoresAhorros.Count > 0;

    public DatosComplementariosInicio()
    {
        ComposicionCartera.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HayComposicionCartera));
        RecuperacionCartera.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HayRecuperacion));
        MayoresAhorros.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HayMayoresAhorros));
    }

    public void Publicar(ResumenInicioDto foto)
    {
        AhorroTotal = Dinero(foto.AhorroTotal);
        DetalleAhorro = FormattableString.Invariant($"{foto.CuentasActivas:N0} cuentas activas · USD");
        CarteraTotal = Dinero(foto.CapitalPendiente);
        DetalleCartera = "Capital pendiente de créditos activos · USD";
        TotalCreditos = foto.EstadosCredito.Sum(e => e.Cantidad).ToString("N0", CultureInfo.InvariantCulture);
        EstadoConsulta = $"Todas las agencias · USD · Situación actual al {foto.FechaConsulta:dd/MM/yyyy}. El período filtra altas y movimientos de caja.";
        MensajeVacio = "No hay registros para este indicador.";
        Reemplazar(ComposicionCartera, foto.EstadosCredito.Select(e => new DatoGrafico(e.Etiqueta, e.Cantidad,
            e.Cantidad.ToString("N0", CultureInfo.InvariantCulture), ColorEstado(e.Etiqueta))));
        Reemplazar(CalidadCapital, foto.CalidadCapital.Where(e => e.Monto > 0).Select(e =>
            new DatoGrafico(e.Etiqueta, (double)e.Monto, Dinero(e.Monto), e.Etiqueta == "Al día" ? "#2E8B57" : "#B42318")));
        CapitalPorProducto = foto.CapitalPorProducto.Where(e => e.Monto > 0).Select(e =>
            new DatoGrafico(e.Etiqueta, (double)e.Monto, Dinero(e.Monto), "#1B4965") { Detalle = $"{e.Cantidad} créditos" }).ToArray();
        MaxCapitalProducto = Math.Max(1, CapitalPorProducto.Select(e => e.Valor).DefaultIfEmpty().Max());
        CapitalRecuperado = Dinero(foto.CapitalPagadoCronograma);
        CapitalPendiente = Dinero(foto.CapitalPendiente);
        var capitalTotal = foto.CapitalPagadoCronograma + foto.CapitalPendiente;
        PorcentajeRecuperacion = capitalTotal > 0
            ? (foto.CapitalPagadoCronograma * 100 / capitalTotal).ToString("N1", CultureInfo.InvariantCulture) + " %" : "—";
        RecuperacionCartera.Clear();
        if (foto.CapitalPagadoCronograma > 0) RecuperacionCartera.Add(new("Recuperado", (double)foto.CapitalPagadoCronograma, CapitalRecuperado, "#2E8B57"));
        if (foto.CapitalPendiente > 0) RecuperacionCartera.Add(new("Pendiente", (double)foto.CapitalPendiente, CapitalPendiente, "#1B4965"));
        var mes = new DateOnly(foto.FechaConsulta.Year, foto.FechaConsulta.Month, 1).AddMonths(-11);
        Desembolsos = Enumerable.Range(0, 12).Select(i =>
        {
            var fecha = mes.AddMonths(i);
            var monto = foto.Desembolsos.FirstOrDefault(d => d.Anio == fecha.Year && d.Mes == fecha.Month)?.Monto ?? 0;
            var cultura = CultureInfo.GetCultureInfo("es-EC");
            return new DatoGrafico(fecha.ToString("MMM yy", cultura), (double)monto, Dinero(monto), "#1B4965")
            {
                Detalle = fecha.ToString("MMMM yyyy", cultura)
            };
        }).ToArray();
        MaxDesembolsos = Math.Max(1, Desembolsos.Max(e => e.Valor));
        CapitalDesembolsadoMes = Desembolsos[^1].TextoValor;
    }

    public void NoDisponible(string mensaje)
    {
        AhorroTotal = CarteraTotal = TotalCreditos = PorcentajeRecuperacion = CapitalRecuperado = CapitalPendiente = CapitalDesembolsadoMes = "—";
        DetalleAhorro = DetalleCartera = "Información no disponible";
        EstadoConsulta = MensajeVacio = mensaje;
        ComposicionCartera.Clear(); RecuperacionCartera.Clear();
        CalidadCapital.Clear(); CapitalPorProducto = []; Desembolsos = [];
        MaxDesembolsos = MaxCapitalProducto = 1;
    }

    internal void PublicarMayoresAhorros(IReadOnlyList<MayorAhorroInicioDto> socios)
    {
        Reemplazar(MayoresAhorros, socios.Select((s, i) => new SocioMayorAhorroInicio(i + 1, s.Nombre, Dinero(s.Saldo))));
        MensajeMayoresAhorros = "No hay saldos para este indicador.";
        MostrarMayoresAhorros = true;
    }

    internal void RetirarMayoresAhorros()
    {
        MayoresAhorros.Clear();
        MostrarMayoresAhorros = false;
    }

    internal void PublicarProyeccion(ProyeccionCajaCalculada resultado, decimal saldoActual)
    {
        SaldoBaseProyeccion = Dinero(saldoActual);
        SaldoProyectado = resultado.Saldo.HasValue ? Dinero(resultado.Saldo.Value) : "Historial insuficiente";
        var periodo = $"Historial del {resultado.Desde:dd/MM/yyyy} al {resultado.Hasta:dd/MM/yyyy}: {resultado.DiasConOperaciones} días con operaciones.";
        if (!resultado.Saldo.HasValue)
        {
            DetalleProyeccion = $"{periodo} Se necesitan al menos {ProyeccionCajaCalculada.MinimoDiasConOperaciones} días con entradas o salidas para estimar.";
            return;
        }
        DetalleProyeccion = $"Al {resultado.FechaEstimada:dd/MM/yyyy}: saldo actual + promedio neto diario × {ProyeccionCajaCalculada.DiasHorizonte} días. Promedio diario aproximado: {Dinero(resultado.PromedioNetoDiario)}. " +
            $"{periodo} El promedio divide entre los 30 días naturales, incluidos los días sin operaciones. " +
            "Excluye aperturas y ajustes. Supone que continúa el ritmo reciente; no incluye cambios futuros del fondo de caja." +
            (resultado.Saldo.Value < 0 ? " Déficit estimado: revise la disponibilidad de efectivo." : "");
    }

    internal void ProyeccionNoDisponible(string mensaje, decimal? saldoActual = null)
    {
        SaldoProyectado = "Sin estimación";
        SaldoBaseProyeccion = saldoActual.HasValue ? Dinero(saldoActual.Value) : "No disponible";
        DetalleProyeccion = mensaje;
    }

    private static string Dinero(decimal monto) => "$" + monto.ToString("N2", CultureInfo.InvariantCulture);
    private static void Reemplazar<T>(ObservableCollection<T> destino, IEnumerable<T> valores)
    {
        destino.Clear();
        foreach (var valor in valores) destino.Add(valor);
    }
    private static string ColorEstado(string estado) => estado switch
    {
        nameof(SICAFIN.Domain.Creditos.EstadoCredito.Activo) => "#2E8B57",
        nameof(SICAFIN.Domain.Creditos.EstadoCredito.Pagado) => "#137C8B",
        nameof(SICAFIN.Domain.Creditos.EstadoCredito.Rechazado) => "#B42318",
        nameof(SICAFIN.Domain.Creditos.EstadoCredito.Aprobado) => "#986400",
        _ => "#1B4965"
    };
}

public sealed record SocioMayorAhorroInicio(int Posicion, string Nombre, string SaldoTexto);
