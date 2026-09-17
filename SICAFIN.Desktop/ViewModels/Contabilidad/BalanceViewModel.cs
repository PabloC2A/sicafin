using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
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
public sealed partial class BalanceViewModel : ViewModelBase, IBusyState
{
    private readonly IMediator _mediador = null!;
    private readonly SesionActual _sesion = null!;
    private readonly IServicioReportes _reportes = null!;
    private NavigationStore? _navigationStore;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBusy))]
    private bool _ocupado;

    public bool IsBusy => Ocupado;

    [ObservableProperty]
    private string _busyMessage = "Consultando balance...";

    [ObservableProperty]
    private int _anio = DateTime.Now.Year;

    [ObservableProperty]
    private int _mes = DateTime.Now.Month;

    public ObservableCollection<BalanceLineaDto> Balance { get; } = [];

    public decimal TotalDeudor => Balance.Sum(l => l.SaldoDeudor);
    public decimal TotalAcreedor => Balance.Sum(l => l.SaldoAcreedor);

    public BalanceViewModel(IMediator mediador, SesionActual sesion, IServicioReportes reportes)
    {
        _mediador = mediador;
        _sesion = sesion;
        _reportes = reportes;
        _ = ConsultarAsync(CancellationToken.None);
    }

    public BalanceViewModel() : this(
        App.Servicios != null ? App.Servicios.GetService<IMediator>()! : null!,
        App.Servicios != null ? App.Servicios.GetService<SesionActual>()! : null!,
        App.Servicios != null ? App.Servicios.GetService<IServicioReportes>()! : null!) { }

    public void SetNavigationStore(NavigationStore navigationStore)
    {
        _navigationStore = navigationStore;
    }

    [RelayCommand]
    private async Task ConsultarAsync(CancellationToken ct)
    {
        if (Anio < 2000 || Anio > 2100 || Mes < 1 || Mes > 12)
        {
            _navigationStore?.ShowError("Año o mes inválido para el balance.");
            return;
        }

        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new ConsultarBalanceComprobacion(Anio, Mes), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            Balance.Clear();
            foreach (var l in r.Valor)
            {
                Balance.Add(l);
            }

            OnPropertyChanged(nameof(TotalDeudor));
            OnPropertyChanged(nameof(TotalAcreedor));
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore?.ShowError(ex.Message);
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private async Task ExportarExcelAsync(CancellationToken ct)
    {
        if (Balance.Count == 0)
        {
            _navigationStore?.ShowError("Nada por exportar. Consulte primero un período con saldos.");
            return;
        }

        try
        {
            Ocupado = true;
            BusyMessage = "Generando balance en Excel...";
            var xls = _reportes.BalanceExcel([.. Balance]);
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Sicafin", "reportes");
            Directory.CreateDirectory(dir);
            var ruta = Path.Combine(dir, $"balance-{Anio}{Mes:D2}-{DateTime.Now:HHmmss}.xlsx");
            await File.WriteAllBytesAsync(ruta, xls, ct);
            _navigationStore?.ShowSuccess($"Balance exportado en:\n{ruta}", "Reporte Generado");
        }
        catch (Exception ex)
        {
            _navigationStore?.ShowError($"Error al exportar Excel: {ex.Message}");
        }
        finally
        {
            Ocupado = false;
        }
    }
}
