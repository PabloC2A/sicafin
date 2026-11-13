using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Material.Icons;
using MediatR;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Common;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Application.Inicio;
using SICAFIN.Desktop.Controls.Charts;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.Services;
using SICAFIN.Domain.Clientes;

namespace SICAFIN.Desktop.ViewModels.Inicio;

/// <summary>
/// Alerta operativa del Home: título, detalle, icono y acción de navegación.
/// </summary>
public sealed record AlertaOperativa(
    string Titulo,
    string Detalle,
    MaterialIconKind Icono,
    string AccionTexto,
    System.Windows.Input.ICommand Accion);

/// <summary>
/// Portada del sistema (equivale al home de bienvenida de Mifos):
/// saludo al usuario, estado del turno de caja, mora resumida y accesos rápidos.
/// Solo lectura de consultas existentes; la navegación usa rutas registradas.
/// </summary>
public sealed partial class InicioViewModel : ViewModelBase
{
    private readonly IMediator _mediador;
    private readonly NavigationStore _navigationStore;
    private readonly DateOnly _hoy;
    private IReadOnlyList<ClienteDto> _todosSocios = [];
    private IReadOnlyList<FilaCarteraDto> _filasMora = [];
    private IReadOnlyList<SICAFIN.Application.Caja.Dtos.MovimientoCajaDto> _movimientosCaja = [];
    private bool _sincronizandoPeriodo;
    private int _revisionConsulta;
    public DatosComplementariosInicio Complementarios { get; } = new();

    [ObservableProperty]
    private string _nombreUsuario = string.Empty;

    [ObservableProperty]
    private string _rolUsuario = string.Empty;

    [ObservableProperty]
    private string _fechaActual = string.Empty;

    [ObservableProperty]
    private TurnoCajaDto? _turnoActivo;

    [ObservableProperty]
    private int _creditosEnMora;

    public bool UsaPeriodoPersonalizado => PresetSeleccionado == "Personalizado";

    public string[] PresetsFiltro { get; } =
    [
        "Últimos 30 días",
        "Últimos 90 días",
        "Año actual",
        "Todo",
        "Personalizado",
    ];

    [ObservableProperty]
    private string _presetSeleccionado = "Últimos 90 días";

    [ObservableProperty]
    private DateTime? _desde;

    [ObservableProperty]
    private DateTime? _hasta;

    [ObservableProperty]
    private string _sociosActivos = "0";

    [ObservableProperty]
    private string? _sociosActivosTendencia;

    [ObservableProperty]
    private string _sociosActivosTendenciaKind = "neutra";

    [ObservableProperty]
    private string _altasPeriodo = "0";

    [ObservableProperty]
    private string? _altasTendencia;

    [ObservableProperty]
    private string _altasTendenciaKind = "neutra";

    [ObservableProperty]
    private string _pendientes = "0";

    [ObservableProperty]
    private string? _pendientesTendencia;

    [ObservableProperty]
    private string _pendientesTendenciaKind = "neutra";

    [ObservableProperty]
    private string _carteraRiesgo = "$0";

    [ObservableProperty]
    private string _carteraRiesgoSub = "Sin atrasos";

    [ObservableProperty]
    private string _creditosMora = "0";

    [ObservableProperty]
    private string _creditosMoraSub = "Al día";

    [ObservableProperty]
    private string _diasMoraProm = "—";

    [ObservableProperty]
    private string _diasMoraPromSub = "Sin atrasos";

    [ObservableProperty]
    private string _sociosEnMora = "0 %";

    [ObservableProperty]
    private string _sociosEnMoraSub = "Sin atrasos";

    [ObservableProperty]
    private DatoGrafico[] _puntosAltas = [];

    [ObservableProperty]
    private double _maxAltas = 1;

    [ObservableProperty]
    private DatoGrafico[] _puntosFlujo = [];

    [ObservableProperty]
    private PuntoFlujoComparativo[] _flujoComparativo = [];

    [ObservableProperty]
    private string _agrupacionFlujo = "";

    [ObservableProperty]
    private bool _mostrarFlujo;

    [ObservableProperty]
    private string _notaCoberturaFlujo = "Información de caja no disponible.";

    [ObservableProperty]
    private double _maxFlujo = 1;

    [ObservableProperty]
    private double _minFlujo;

    [ObservableProperty]
    private string _flujoIngresos = "$0";

    [ObservableProperty]
    private string _flujoEgresos = "$0";

    [ObservableProperty]
    private string _flujoNeto = "$0";

    [ObservableProperty]
    private bool _tieneFlujo;

    [ObservableProperty]
    private AlertaOperativa[] _alertas = [];

    [ObservableProperty]
    private bool _todoAlDia = true;

    [ObservableProperty]
    private DatoGrafico[] _segmentosSocios = [];

    [ObservableProperty]
    private string _totalSociosTablero = "0";

    [ObservableProperty]
    private DatoGrafico[] _barrasMora = [];

    [ObservableProperty]
    private double _maxMora = 1;

    [ObservableProperty]
    private string _totalMoraTablero = "$0";

    public string Saludo => string.IsNullOrWhiteSpace(NombreUsuario)
        ? "Bienvenido a SICAFIN"
        : $"Bienvenido, {NombreUsuario}";

    public string TurnoTexto => TurnoActivo is null
        ? "Sin turno de caja abierto"
        : $"Turno abierto · {TurnoActivo.OperadorUsuario}";

    public string TurnoBadgeKind => TurnoActivo is null ? "active" : "success";

    public string TurnoKpi => TurnoActivo is null ? "Cerrado" : "Abierto";

    public string TurnoKpiDetalle => TurnoActivo is null
        ? "Abra un turno para operar"
        : $"{TurnoActivo.OperadorUsuario}";

    public string SaldoTurnoActual => TurnoActivo is null
        ? "Sin turno abierto"
        : $"${TurnoActivo.SaldoSistema.ToString("N2", CultureInfo.InvariantCulture)}";

    public string MoraTexto => CreditosEnMora == 0
        ? "Sin cuotas atrasadas"
        : $"{CreditosEnMora} con cuotas atrasadas";

    public string MoraBadgeKind => CreditosEnMora == 0 ? "success" : "error";

    public string SociosMoraCantidad => _filasMora.Select(f => f.ClienteId).Distinct().Count().ToString("N0", CultureInfo.InvariantCulture);
    public string ResumenMora => CreditosEnMora == 0
        ? "No hay créditos con cuotas atrasadas."
        : $"{CreditosEnMora} {(CreditosEnMora == 1 ? "crédito" : "créditos")} con atraso · {CarteraRiesgo} de deuda total.";
    public string ResumenAltas => $"{AltasPeriodo} altas en el período seleccionado.";
    public string ResumenTurno => TurnoActivo is null ? "El turno de caja está cerrado." : $"Turno de caja del operador {TurnoActivo.OperadorUsuario}, abierto por {TurnoActivo.AbiertoPor}.";
    public string ResumenAlertas => Alertas.Length == 1 ? "1 aviso operativo" : $"{Alertas.Length} avisos operativos";
    public string Recomendacion => CreditosEnMora > 0
        ? "Revise los créditos atrasados y dé seguimiento a su cobranza."
        : "Mantenga actualizada la información de socios y caja.";

    public InicioViewModel(IMediator mediador, NavigationStore navigationStore, IFechaOperativa fecha)
    {
        BusyMessage = "Cargando inicio...";
        _navigationStore = navigationStore;
        _mediador = mediador;
        _hoy = fecha.Hoy;
        FechaActual = FormatoFecha.Larga(_hoy);
        IniciarCarga(CargarAsync, _navigationStore.MostrarErrorInesperado);
    }

    public void Inicializar(string nombreUsuario, string rolUsuario)
    {
        NombreUsuario = nombreUsuario;
        RolUsuario = rolUsuario;
        OnPropertyChanged(nameof(Saludo));
    }

    partial void OnNombreUsuarioChanged(string value) => OnPropertyChanged(nameof(Saludo));
    partial void OnTurnoActivoChanged(TurnoCajaDto? value)
    {
        OnPropertyChanged(nameof(TurnoTexto));
        OnPropertyChanged(nameof(TurnoBadgeKind));
        OnPropertyChanged(nameof(TurnoKpi));
        OnPropertyChanged(nameof(TurnoKpiDetalle));
        OnPropertyChanged(nameof(SaldoTurnoActual));
        OnPropertyChanged(nameof(ResumenTurno));
    }
    partial void OnCreditosEnMoraChanged(int value)
    {
        OnPropertyChanged(nameof(MoraTexto));
        OnPropertyChanged(nameof(MoraBadgeKind));
        OnPropertyChanged(nameof(ResumenMora));
        OnPropertyChanged(nameof(Recomendacion));
    }

    [RelayCommand]
    private void IrVentanilla() => _navigationStore.IrATurno();

    [RelayCommand]
    private void IrCobro() => _navigationStore.SolicitarNavegacion(Rutas.CobroCredito);

    [RelayCommand]
    private void IrSolicitud() => _navigationStore.SolicitarNavegacion(Rutas.SolicitudCredito);

    [RelayCommand]
    private void IrCartera() => _navigationStore.SolicitarNavegacion(Rutas.CarteraCredito);

    [RelayCommand]
    private void IrPadron() => _navigationStore.SolicitarNavegacion(Rutas.PadronClientes);

    [RelayCommand]
    private async Task RecargarAsync(CancellationToken ct)
    {
        await CargarAsync(ct);
    }

    partial void OnPresetSeleccionadoChanged(string value)
    {
        OnPropertyChanged(nameof(UsaPeriodoPersonalizado));
        if (_sincronizandoPeriodo)
        {
            return;
        }

        _sincronizandoPeriodo = true;
        try
        {
            if (value != "Personalizado")
            {
                Desde = null;
                Hasta = null;
            }
        }
        finally
        {
            _sincronizandoPeriodo = false;
        }

        AplicarPeriodo();
    }

    partial void OnDesdeChanged(DateTime? value) => AlCambiarFechaManual();

    partial void OnHastaChanged(DateTime? value) => AlCambiarFechaManual();

    private void AlCambiarFechaManual()
    {
        if (_sincronizandoPeriodo)
        {
            return;
        }

        _sincronizandoPeriodo = true;
        try
        {
            if (Desde is not null || Hasta is not null)
            {
                PresetSeleccionado = "Personalizado";
            }
        }
        finally
        {
            _sincronizandoPeriodo = false;
        }

        AplicarPeriodo();
    }

    [ObservableProperty] private bool _desdeInvalida;
    [ObservableProperty] private bool _hastaInvalida;

    private async Task CargarAsync(CancellationToken ct)
    {
        var revision = ++_revisionConsulta;
        using var ligada = CancellationTokenSource.CreateLinkedTokenSource(ct, TokenVida);
        ct = ligada.Token;
        if (DesdeInvalida || HastaInvalida)
        {
            ErrorConsulta = "Corrija las fechas antes de actualizar.";
            return;
        }
        ErrorConsulta = null;
        await EjecutarOperacionAsync(async () =>
        {
            await CargarResumenFinancieroAsync(revision, ct);
            if (ct.IsCancellationRequested || revision != _revisionConsulta) return;
            var turnos = await _mediador.Send(new ObtenerTurnoDelOperador(), ct);
            if (ct.IsCancellationRequested || revision != _revisionConsulta) return;
            if (turnos.EsExitoso) TurnoActivo = turnos.Valor;
            else ErrorConsulta = "No se pudo actualizar el turno de caja. Los datos mostrados pueden corresponder a la consulta anterior.";
            await CargarProyeccionCajaAsync(turnos.EsExitoso ? turnos.Valor : null, revision, turnos.EsExitoso, ct);
            if (ct.IsCancellationRequested || revision != _revisionConsulta) return;

            var mora = await _mediador.Send(new ListarCarteraVencida(), ct);
            if (ct.IsCancellationRequested || revision != _revisionConsulta) return;
            if (mora.EsExitoso) _filasMora = mora.Valor;
            else ErrorConsulta = "No se pudo actualizar la mora. Los datos mostrados pueden corresponder a la consulta anterior.";
            CreditosEnMora = _filasMora.Count;

            // El backend limita cada página a 100. Publicar solo cuando el padrón
            // completo esté disponible evita mostrar totales parciales como definitivos.
            var socios = await _mediador.Send(new ListarClientes(TamanoPagina: 100), ct);
            if (ct.IsCancellationRequested || revision != _revisionConsulta) return;
            if (socios.EsExitoso)
            {
                var acumulados = new List<ClienteDto>(socios.Valor.Items);
                var completo = true;
                for (var pagina = 2; pagina <= socios.Valor.TotalPaginas; pagina++)
                {
                    var siguiente = await _mediador.Send(new ListarClientes(Pagina: pagina, TamanoPagina: 100), ct);
                    if (ct.IsCancellationRequested || revision != _revisionConsulta) return;
                    if (!siguiente.EsExitoso)
                    {
                        completo = false;
                        break;
                    }
                    acumulados.AddRange(siguiente.Valor.Items);
                }
                if (completo) _todosSocios = acumulados;
                else ErrorConsulta = "No se pudo actualizar el padrón completo de socios. Intente actualizar de nuevo.";
            }
            else ErrorConsulta = "No se pudo actualizar el padrón de socios. Intente actualizar de nuevo.";

            (SegmentosSocios, TotalSociosTablero, BarrasMora, MaxMora, TotalMoraTablero) =
                TableroInicioCalculado.CalcularComposicion(_todosSocios, _filasMora);
            var movimientos = await _mediador.Send(new ListarMovimientosCaja(_hoy.AddDays(-364), _hoy), ct);
            if (ct.IsCancellationRequested || revision != _revisionConsulta) return;
            if (movimientos.EsExitoso) _movimientosCaja = movimientos.Valor;
            else ErrorConsulta = "No se pudo actualizar el flujo de caja. Intente actualizar de nuevo.";
            TieneFlujo = movimientos.EsExitoso;
            AplicarPeriodo();
        }, ex => { if (revision != _revisionConsulta || ct.IsCancellationRequested) return; ErrorConsulta = "No se pudo actualizar todo el tablero. Intente de nuevo; los datos anteriores pueden seguir visibles."; _navigationStore.MostrarErrorInesperado(ex); }, sigueVigente: () => revision == _revisionConsulta && !ct.IsCancellationRequested);
    }

    private async Task CargarResumenFinancieroAsync(int revision, CancellationToken ct)
    {
        try
        {
            var resumen = await _mediador.Send(new ObtenerResumenInicio(), ct);
            if (ct.IsCancellationRequested || revision != _revisionConsulta) return;
            if (resumen is { EsExitoso: true }) Complementarios.Publicar(resumen.Valor);
            else Complementarios.NoDisponible(resumen?.Errores.Any(e => e.Codigo == "FORBIDDEN") == true
                ? "Se requiere permiso para ver reportes financieros."
                : "No se pudo actualizar el resumen financiero. Intente actualizar de nuevo.");
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
        catch (Exception)
        {
            if (!ct.IsCancellationRequested && revision == _revisionConsulta)
                Complementarios.NoDisponible("No se pudo actualizar el resumen financiero. Intente actualizar de nuevo.");
        }
    }

    private async Task CargarProyeccionCajaAsync(TurnoCajaDto? actual, int revision, bool turnoDisponible, CancellationToken ct)
    {
        if (actual is null || !actual.EstaAbierto)
        {
            Complementarios.ProyeccionNoDisponible(turnoDisponible
                ? "Abra un turno y actualice Inicio. La estimación usa únicamente el historial de esa caja."
                : "No se pudo consultar el saldo actual de caja. Intente actualizar de nuevo.");
            return;
        }
        try
        {
            var historial = await _mediador.Send(new ListarTurnos(actual.CajaId), ct);
            if (ct.IsCancellationRequested || revision != _revisionConsulta) return;
            if (historial is { EsExitoso: true })
                Complementarios.PublicarProyeccion(ProyeccionCajaCalculada.Calcular(actual, historial.Valor, _hoy), actual.SaldoSistema);
            else Complementarios.ProyeccionNoDisponible("No se pudo consultar el historial de esta caja. Intente actualizar de nuevo.", actual.SaldoSistema);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
        catch (Exception)
        {
            if (!ct.IsCancellationRequested && revision == _revisionConsulta)
                Complementarios.ProyeccionNoDisponible("No se pudo actualizar la proyección de caja. Intente actualizar de nuevo.", actual.SaldoSistema);
        }
    }


    private void ConstruirAlertas()
    {
        var alertas = new List<AlertaOperativa>();
        var pendientes = _todosSocios.Count(s => s.Estado == nameof(EstadoCliente.Pendiente));
        if (pendientes > 0)
        {
            alertas.Add(new AlertaOperativa(
                $"{pendientes.ToString("N0", CultureInfo.InvariantCulture)} solicitudes pendientes",
                "Socios por aprobar en la lista",
                MaterialIconKind.AccountClockOutline,
                "Ver lista",
                IrPadronCommand));
        }

        var tramoCritico = _filasMora
            .GroupBy(f => f.Rango)
            .OrderByDescending(g => g.Sum(f => f.TotalAdeudado))
            .FirstOrDefault();
        if (tramoCritico is not null)
        {
            var total = tramoCritico.Sum(f => f.TotalAdeudado);
            alertas.Add(new AlertaOperativa(
                $"${total.ToString("N0", CultureInfo.InvariantCulture)} en tramo {tramoCritico.Key}",
                $"{tramoCritico.Count().ToString("N0", CultureInfo.InvariantCulture)} créditos concentran el atraso",
                MaterialIconKind.AlertOutline,
                "Ver atrasos",
                IrCarteraCommand));
        }

        if (TurnoActivo is null)
        {
            alertas.Add(new AlertaOperativa(
                "Turno de caja cerrado",
                "Abra un turno para operar en ventanilla",
                MaterialIconKind.CashRegister,
                "Abrir turno",
                IrVentanillaCommand));
        }

        Alertas = alertas.ToArray();
        TodoAlDia = alertas.Count == 0;
        OnPropertyChanged(nameof(ResumenAlertas));
    }

    private void AplicarPeriodo()
    {
        var tablero = TableroInicioCalculado.Calcular(_todosSocios, _filasMora, _movimientosCaja,
            _hoy, TieneFlujo, PresetSeleccionado, Desde, Hasta);
        SociosActivos = tablero.SociosActivos;
        SociosActivosTendencia = tablero.SociosActivosTendencia;
        SociosActivosTendenciaKind = tablero.SociosActivosTendenciaKind;
        AltasPeriodo = tablero.AltasPeriodo;
        AltasTendencia = tablero.AltasTendencia;
        AltasTendenciaKind = tablero.AltasTendenciaKind;
        Pendientes = tablero.Pendientes;
        PendientesTendencia = tablero.PendientesTendencia;
        PendientesTendenciaKind = tablero.PendientesTendenciaKind;
        CarteraRiesgo = tablero.CarteraRiesgo;
        CarteraRiesgoSub = tablero.CarteraRiesgoSub;
        CreditosMora = tablero.CreditosMora;
        CreditosMoraSub = tablero.CreditosMoraSub;
        DiasMoraProm = tablero.DiasMoraProm;
        DiasMoraPromSub = tablero.DiasMoraPromSub;
        SociosEnMora = tablero.SociosEnMora;
        SociosEnMoraSub = tablero.SociosEnMoraSub;
        PuntosAltas = tablero.PuntosAltas;
        MaxAltas = tablero.MaxAltas;
        PuntosFlujo = tablero.PuntosFlujo;
        FlujoComparativo = tablero.FlujoComparativo;
        AgrupacionFlujo = tablero.AgrupacionFlujo;
        MostrarFlujo = TieneFlujo && tablero.HayCoberturaFlujo;
        NotaCoberturaFlujo = tablero.NotaCoberturaFlujo;
        OnPropertyChanged(nameof(SociosMoraCantidad));
        OnPropertyChanged(nameof(ResumenMora));
        OnPropertyChanged(nameof(ResumenAltas));
        if (TieneFlujo)
        {
            MaxFlujo = tablero.MaxFlujo;
            MinFlujo = tablero.MinFlujo;
            FlujoIngresos = tablero.FlujoIngresos;
            FlujoEgresos = tablero.FlujoEgresos;
            FlujoNeto = tablero.FlujoNeto;
        }
        ConstruirAlertas();
    }
}
