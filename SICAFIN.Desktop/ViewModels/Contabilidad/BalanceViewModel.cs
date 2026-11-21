using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Consultas;
using SICAFIN.Application.Contabilidad.Dtos;
using SICAFIN.Application.Reporting;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.Presentation.Pagination;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Contabilidad;

/// <summary>
/// Balance de comprobación por año y mes con exportación a Excel.
/// </summary>
public sealed partial class BalanceViewModel : ViewModelBase
{
    private long _revisionContexto;
    private Func<bool> CapturarContexto()
    {
        var vida = TokenVida; var version = _sesion.Version; var revision = _revisionContexto;
        return () => !vida.IsCancellationRequested && version == _sesion.Version && revision == _revisionContexto;
    }

    private Task<T> EnviarAsync<T>(IRequest<T> solicitud, CancellationToken ct)
        => SolicitudVigente.EnviarAsync(_mediador, solicitud, _sesion, CapturarContexto(), TokenVida, ct);

    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly IServicioReportes _reportes;
    private readonly IExportadorReportes _exportador;
    private readonly NavigationStore _navigationStore;

    [ObservableProperty]
    private int _anio;

    [ObservableProperty]
    private int _mes;

    public ObservableCollection<BalanceLineaDto> Balance { get; } = [];

    public PaginadorLista<BalanceLineaDto> PaginadorBalance { get; } = new(8);
    public decimal TotalDeudor => Balance.Sum(l => l.SaldoDeudor);

    public decimal TotalAcreedor => Balance.Sum(l => l.SaldoAcreedor);

    /// <summary>Sello de cuadre para la franja resumen (solo lectura).</summary>
    public decimal DiferenciaBalance => TotalDeudor - TotalAcreedor;

    public bool BalanceCuadrado => DiferenciaBalance == 0;

    partial void OnAnioChanged(int value)
    {
        RevalidarSiTieneError(nameof(Anio), ValidarPeriodo);
        RevalidarSiTieneError(nameof(Mes), ValidarPeriodo);
        ConsultarCommand.NotifyCanExecuteChanged();
    }

    partial void OnMesChanged(int value)
    {
        RevalidarSiTieneError(nameof(Anio), ValidarPeriodo);
        RevalidarSiTieneError(nameof(Mes), ValidarPeriodo);
        ConsultarCommand.NotifyCanExecuteChanged();
    }

    private bool PuedeConsultar() =>
        ObtenerError(nameof(Anio)) is null && ObtenerError(nameof(Mes)) is null;

    private bool ValidarPeriodo()
    {
        bool valido = Anio >= 2000 && Anio <= 2100 && Mes >= 1 && Mes <= 12;
        AsignarError(nameof(Anio), valido ? null : "Elija un año y mes válidos.");
        AsignarError(nameof(Mes), valido ? null : "Elija un año y mes válidos.");
        return valido;
    }

    public BalanceViewModel(IMediator mediador, SesionActual sesion, IServicioReportes reportes, NavigationStore navigationStore, IFechaOperativa fecha, IExportadorReportes? exportador = null)
    {
        BusyMessage = "Consultando balance...";
        Anio = fecha.Hoy.Year;
        Mes = fecha.Hoy.Month;
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
        _reportes = reportes;
        _exportador = exportador ?? new ExportadorReportes();
        Balance.CollectionChanged += (_, _) =>
        {
            PaginadorBalance.RefrescarFuente(Balance);
            NotificarEstadoConsulta();
        };
        IniciarCarga(ConsultarAsync, _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand(CanExecute = nameof(PuedeConsultar))]
    private async Task ConsultarAsync(CancellationToken ct)
    {
        _revisionContexto++;
        if (!ValidarPeriodo())
        {
            ConsultarCommand.NotifyCanExecuteChanged();
            return;
        }

        var anioConsulta = Anio;
        var mesConsulta = Mes;
        ErrorConsulta = null;
        await EjecutarOperacionAsync(async () =>
        {
            if (!await CargaColecciones.CargarAsync(Balance, token => EnviarAsync(new ConsultarBalanceComprobacion(anioConsulta, mesConsulta), token), _navigationStore, ct))
            {
                ErrorConsulta = "No se pudo consultar el balance. Se conservan los datos del último período consultado, si existen.";
                return;
            }
            AnioConsultado = anioConsulta;
            MesConsultado = mesConsulta;
            NotificarEstadoConsulta();
            OnPropertyChanged(nameof(TotalDeudor));
            OnPropertyChanged(nameof(TotalAcreedor));
            OnPropertyChanged(nameof(DiferenciaBalance));
            OnPropertyChanged(nameof(BalanceCuadrado));
        }, ex =>
        {
            ErrorConsulta = "No se pudo consultar el balance. Intente nuevamente.";
            _navigationStore.MostrarErrorInesperado(ex);
        });
    }

    [RelayCommand(CanExecute = nameof(PuedeExportar))]
    private async Task ExportarExcelAsync(CancellationToken ct)
    {
        if (IsBusy || TokenVida.IsCancellationRequested) return;
        using var ligada = CancellationTokenSource.CreateLinkedTokenSource(ct, TokenVida);
        ct = ligada.Token;
        var contexto = CapturarContexto();
        bool Vigente() => !ct.IsCancellationRequested && contexto();
        if (Balance.Count == 0)
        {
            _navigationStore.MostrarError("Nada por exportar. Consulte primero un período con saldos.");
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            var saldos = Balance.ToArray();
            var nombreArchivo = GuardadorReportes.NombreUnico($"balance-{AnioConsultado}{MesConsultado:D2}", "xlsx");
            var xls = await GeneracionExcel.EjecutarAsync(() => _reportes.BalanceExcel(saldos), ct);
            if (!Vigente()) return;

            var ruta = await _exportador.GuardarYAbrirAsync(xls, nombreArchivo, ct);
            if (!Vigente()) return;
            _navigationStore.MostrarExito($"Balance exportado en:\n{ruta}", "Reporte Generado");
        }, ex => { if (Vigente()) _navigationStore.MostrarErrorInesperado(ex, "Error al exportar Excel"); }, mensaje: "Generando balance en Excel...");
    }
}
