using System.Collections.ObjectModel;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Application.Creditos.Dtos;
using SICAFIN.Application.Reporting;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Pagination;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Creditos;

/// <summary>
/// Cartera vencida, reestructuración con cuatro ojos y ejecución de garantes.
/// Las acciones delegan sus formularios y validaciones a presentadores independientes.
/// </summary>
public sealed partial class CreditoCarteraViewModel : PagedViewModelBase<FilaCarteraDto>, IContextoAccionesCartera
{
    private readonly IMediator _mediador;
    private readonly IServicioReportes _reportes;
    private readonly NavigationStore _navigationStore;

    [ObservableProperty]
    private CreditoDto? _credito;

    [ObservableProperty]
    private TurnoCajaDto? _turnoActivo;

    [ObservableProperty]
    private string? _columnaOrden;

    [ObservableProperty]
    private bool _ordenAscendente = true;

    public ObservableCollection<MedioPagoDto> MediosPago { get; } = [];
    public ObservableCollection<FilaCarteraDto> CarteraVencida { get; } = [];

    public ObservableCollection<string> RangosFiltro { get; } = ["Todos"];

    [ObservableProperty]
    private string _rangoFiltro = "Todos";

    public bool PuedeReestructurar => Credito?.PuedeReestructurarse == true;
    public bool TieneGarantes => Credito != null && Credito.Garantes.Count > 0;

    /// <summary>Totales de la mora filtrada para la franja resumen (solo lectura).</summary>
    public int TotalOperaciones => TotalItems;

    public decimal TotalSaldo => FilasFiltradas().Sum(f => f.SaldoCapital);

    public decimal TotalAdeudadoCartera => FilasFiltradas().Sum(f => f.TotalAdeudado);

    private IEnumerable<FilaCarteraDto> FilasFiltradas() => FilterItems(SearchText ?? string.Empty);

    private void RefrescarTotales()
    {
        OnPropertyChanged(nameof(TotalOperaciones));
        OnPropertyChanged(nameof(TotalSaldo));
        OnPropertyChanged(nameof(TotalAdeudadoCartera));
    }
    /// <summary>
    /// La tabla de mora se pagina en memoria (DisplayedItems): la fuente
    /// completa queda en <see cref="CarteraVencida"/> para el PDF.
    /// </summary>
    protected override IEnumerable<FilaCarteraDto> FilterItems(string search)
    {
        IEnumerable<FilaCarteraDto> filas = CarteraVencida;
        if (RangoFiltro != "Todos")
        {
            filas = filas.Where(f => f.Rango == RangoFiltro);
        }

        if (string.IsNullOrWhiteSpace(search))
        {
            return filas;
        }

        var filtro = search.Trim();
        return filas.Where(f =>
            f.NumeroCredito.Contains(filtro, StringComparison.OrdinalIgnoreCase) ||
            f.Titular.Contains(filtro, StringComparison.OrdinalIgnoreCase) ||
            f.Rango.Contains(filtro, StringComparison.OrdinalIgnoreCase));
    }

    partial void OnRangoFiltroChanged(string value)
    {
        CurrentPage = 1;
        UpdatePagination();
        RefrescarTotales();
    }

    [RelayCommand]
    private void ElegirRango(string? rango)
    {
        if (!string.IsNullOrWhiteSpace(rango))
        {
            RangoFiltro = rango;
        }
    }

    [RelayCommand]
    private void AplicarFiltro()
    {
        CurrentPage = 1;
        UpdatePagination();
        RefrescarTotales();
    }

    [RelayCommand]
    private void LimpiarFiltros()
    {
        RangoFiltro = "Todos";
        SearchText = string.Empty;
        RefrescarTotales();
    }

    public CreditoCarteraViewModel(IMediator mediador, SesionActual sesion, IServicioReportes reportes,
        NavigationStore navigationStore, IDialogService? dialogos = null)
    {
        BusyMessage = "Cargando cartera...";
        _mediador = mediador;
        _navigationStore = navigationStore;
        _reportes = reportes;
        Reestructura = new(mediador, sesion, navigationStore, this);
        Garantes = new(mediador, sesion, navigationStore, this,
            dialogos ?? new DialogService(mediador, navigationStore));
        GestionCredito = new(mediador, sesion, navigationStore, this);
        IniciarCarga(ct => CargarAsync(null, ct), _navigationStore.MostrarErrorInesperado);
        CarteraVencida.CollectionChanged += (_, _) => RefrescarTotales();
        PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(SearchText))
            {
                RefrescarTotales();
            }
        };
    }

    partial void OnCreditoChanged(CreditoDto? value)
    {
        Reestructura.NotificarCreditoActualizado();
        Garantes.NotificarCreditoActualizado();
        GestionCredito.NotificarCreditoActualizado();
        OnPropertyChanged(nameof(PuedeReestructurar));
        OnPropertyChanged(nameof(TieneGarantes));
    }

    private Guid? _solicitudAvisoId;
    private Guid? _creditoSolicitado;
    private long _revisionCarga;

    public void Inicializar(CreditoParams? parametros)
    {
        _solicitudAvisoId = parametros?.SolicitudId;
        _creditoSolicitado = parametros?.CreditoId;
        IniciarCarga(ct => CargarAsync(parametros?.CreditoId, ct), _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand]
    private void OrdenarPor(string columna)
    {
        if (ColumnaOrden == columna)
        {
            OrdenAscendente = !OrdenAscendente;
        }
        else
        {
            ColumnaOrden = columna;
            OrdenAscendente = true;
        }

        AplicarOrden();
    }

    private void AplicarOrden()
    {
        // Alcance página en memoria: la fuente completa vive en CarteraVencida
        // y el paginador la rebanada (igual que el orden del padrón).
        if (ColumnaOrden is null)
        {
            return;
        }

        Func<FilaCarteraDto, IComparable> clave = ColumnaOrden switch
        {
            nameof(FilaCarteraDto.NumeroCredito) => f => f.NumeroCredito,
            nameof(FilaCarteraDto.DiasMora) => f => f.DiasMora,
            nameof(FilaCarteraDto.TotalAdeudado) => f => f.TotalAdeudado,
            _ => f => f.Rango,
        };
        var ordenadas = OrdenAscendente
            ? CarteraVencida.OrderBy(clave).ToList()
            : CarteraVencida.OrderByDescending(clave).ToList();
        CarteraVencida.Clear();
        foreach (var f in ordenadas)
        {
            CarteraVencida.Add(f);
        }

        UpdatePagination();
    }

    [RelayCommand]
    private void Volver()
    {
        if (Credito is null)
        {
            _navigationStore.IrACreditos();
            return;
        }

        _navigationStore.IrACreditos(Credito.Id);
    }

    [RelayCommand]
    private async Task ExportarCarteraPdfAsync(CancellationToken ct)
    {
        await EjecutarOperacionAsync(async () =>
        {
            if (CarteraVencida.Count == 0)
            {
                await CargarCarteraVencidaAsync(ct);
            }

            var pdf = _reportes.CarteraVencidaPdf([.. CarteraVencida], "Reporte de Cartera Vencida al Corte");
            var ruta = await GuardadorReportes.GuardarYAbrirAsync(
                pdf, GuardadorReportes.NombreUnico("cartera-vencida", "pdf"), ct);
            _navigationStore.MostrarExito($"Reporte de cartera vencida exportado en:\n{ruta}", "Reporte Generado");
        }, ex => _navigationStore.MostrarErrorInesperado(ex, "Error al generar reporte"), mensaje: "Generando reporte de créditos atrasados...", tragarCancelacion: false);
    }

    private async Task CargarAsync(Guid? creditoId, CancellationToken ct)
    {
        var revision = ++_revisionCarga;
        ErrorCredito = null;
        if (creditoId.HasValue && Credito?.Id != creditoId) Credito = null;
        await EjecutarOperacionAsync(async () =>
        {

            MediosPago.Clear();
            await TurnoCaja.CargarMediosAsync(_mediador, MediosPago, ct);

            TurnoActivo = null;
            TurnoActivo = await TurnoCaja.CargarTurnoAsync(_mediador, ct);

            if (creditoId.HasValue)
            {
                var r = await _mediador.Send(new ObtenerCredito(creditoId.Value), ct);
                ct.ThrowIfCancellationRequested();
                if (revision != _revisionCarga) return;
                if (r.EsExitoso) Credito = r.Valor;
                else { ErrorCredito = "No se pudo consultar el crédito. Actualice antes de operar."; _navigationStore.MostrarErrores(r.Errores); }
            }

            if (revision != _revisionCarga) return;
            await CargarCarteraVencidaAsync(ct);
            await Reestructura.CargarSolicitudesAsync(ct);
            await GestionCredito.CargarGestionAsync(ct);
        }, ex => { ErrorCredito = "No se pudo completar la consulta del crédito."; _navigationStore.MostrarErrorInesperado(ex); });
    }

    private async Task CargarCarteraVencidaAsync(CancellationToken ct)
    {
        ErrorCartera = null;
        if (!await CargaColecciones.CargarAsync(CarteraVencida, token => _mediador.Send(new ListarCarteraVencida(), token), _navigationStore, ct))
        {
            ErrorCartera = "No se pudo consultar la cartera. Los datos previos se conservan si existen.";
            return;
        }

        var titulares = new Dictionary<Guid, string>();
        for (var i = 0; i < CarteraVencida.Count; i++)
        {
            var fila = CarteraVencida[i];
            if (!titulares.TryGetValue(fila.ClienteId, out var titular))
            {
                var socio = await _mediador.Send(new ConsultarCliente(fila.ClienteId), ct);
                titular = socio is { EsExitoso: true } ? socio.Valor.NombreCompleto : fila.Titular;
                titulares[fila.ClienteId] = titular;
            }
            CarteraVencida[i] = fila with { Titular = titular };
        }

        var seleccion = RangoFiltro;
        RangosFiltro.Clear();
        RangosFiltro.Add("Todos");
        foreach (var rango in CarteraVencida.Select(f => f.Rango).Distinct().OrderBy(r => r))
        {
            RangosFiltro.Add(rango);
        }

        RangoFiltro = RangosFiltro.Contains(seleccion) ? seleccion : "Todos";

        AplicarOrden();
        UpdatePagination();
        RefrescarTotales();
    }
}
