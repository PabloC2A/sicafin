using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Consultas;
using SICAFIN.Application.Contabilidad.Dtos;
using SICAFIN.Application.Reporting;
using SICAFIN.Desktop.Navigation;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Contabilidad;

/// <summary>
/// Balance de comprobación por año y mes con exportación a Excel.
/// </summary>
public sealed partial class BalanceViewModel : ViewModelBase
{
    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly IServicioReportes _reportes;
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

    public BalanceViewModel(IMediator mediador, SesionActual sesion, IServicioReportes reportes, NavigationStore navigationStore, IFechaOperativa fecha)
    {
        BusyMessage = "Consultando balance...";
        Anio = fecha.Hoy.Year;
        Mes = fecha.Hoy.Month;
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
        _reportes = reportes;
        IniciarCarga(ConsultarAsync, _navigationStore.MostrarErrorInesperado);
        Balance.CollectionChanged += (_, _) => PaginadorBalance.RefrescarFuente(Balance);
    }

    [RelayCommand(CanExecute = nameof(PuedeConsultar))]
    private async Task ConsultarAsync(CancellationToken ct)
    {
        if (!ValidarPeriodo())
        {
            ConsultarCommand.NotifyCanExecuteChanged();
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            if (!await CargaColecciones.CargarAsync(Balance, token => _mediador.Send(new ConsultarBalanceComprobacion(Anio, Mes), token), _navigationStore, ct))
        {
            return;
        }

            OnPropertyChanged(nameof(TotalDeudor));
            OnPropertyChanged(nameof(TotalAcreedor));
            OnPropertyChanged(nameof(DiferenciaBalance));
            OnPropertyChanged(nameof(BalanceCuadrado));
        }, _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand]
    private async Task ExportarExcelAsync(CancellationToken ct)
    {
        if (Balance.Count == 0)
        {
            _navigationStore.ShowError("Nada por exportar. Consulte primero un período con saldos.");
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            var xls = _reportes.BalanceExcel([.. Balance]);
            var ruta = await GuardadorReportes.GuardarYAbrirAsync(
                xls, GuardadorReportes.NombreUnico($"balance-{Anio}{Mes:D2}", "xlsx"), ct);
            _navigationStore.ShowSuccess($"Balance exportado en:\n{ruta}", "Reporte Generado");
        }, ex => _navigationStore.MostrarErrorInesperado(ex, "Error al exportar Excel"), mensaje: "Generando balance en Excel...", tragarCancelacion: false);
    }
}
