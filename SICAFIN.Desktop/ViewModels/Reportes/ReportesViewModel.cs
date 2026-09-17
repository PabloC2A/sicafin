using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Contabilidad.Consultas;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Application.Reporting;
using SICAFIN.Desktop.Navigation;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Reportes;

/// <summary>
/// Catálogo de reportes (equivale al reports catalog de Mifos, solo con los
/// generadores existentes): libro diario, balance y cartera vencida en
/// PDF/Excel. Todo se guarda en Descargas y se abre al generar.
/// </summary>
public sealed partial class ReportesViewModel : ViewModelBase, IBusyState
{
    private readonly IMediator _mediador = null!;
    private readonly IServicioReportes _reportes = null!;
    private NavigationStore? _navigationStore;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBusy))]
    private bool _ocupado;

    public bool IsBusy => Ocupado;

    [ObservableProperty]
    private string _busyMessage = "Generando reporte...";

    [ObservableProperty]
    private DateTime? _desde = new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1);

    [ObservableProperty]
    private DateTime? _hasta = DateTime.Now;

    [ObservableProperty]
    private int _anio = DateTime.Now.Year;

    [ObservableProperty]
    private int _mes = DateTime.Now.Month;

    public ReportesViewModel(IMediator mediador, IServicioReportes reportes)
    {
        _mediador = mediador;
        _reportes = reportes;
    }

    public ReportesViewModel() : this(
        App.Servicios != null ? App.Servicios.GetService<IMediator>()! : null!,
        App.Servicios != null ? App.Servicios.GetService<IServicioReportes>()! : null!) { }

    public void SetNavigationStore(NavigationStore navigationStore)
    {
        _navigationStore = navigationStore;
    }

    private bool RangoLibroValido(out DateOnly d, out DateOnly h)
    {
        d = default;
        h = default;
        if (Desde is null || Hasta is null)
        {
            _navigationStore?.ShowError("Seleccione el rango de fechas del libro.");
            return false;
        }

        if (Desde > Hasta)
        {
            _navigationStore?.ShowError("La fecha inicial no puede ser mayor a la final.");
            return false;
        }

        d = DateOnly.FromDateTime(Desde.Value.Date);
        h = DateOnly.FromDateTime(Hasta.Value.Date);
        return true;
    }

    private bool PeriodoBalanceValido()
    {
        if (Anio < 2000 || Anio > 2100 || Mes < 1 || Mes > 12)
        {
            _navigationStore?.ShowError("Año o mes inválido para el balance.");
            return false;
        }

        return true;
    }

    [RelayCommand]
    private async Task GenerarLibroPdfAsync(CancellationToken ct)
    {
        if (!RangoLibroValido(out var d, out var h))
            return;

        await GenerarAsync($"Libro diario {d:yyyy-MM-dd} a {h:yyyy-MM-dd}",
            $"libro-{DateTime.Now:yyyyMMdd-HHmmss}.pdf",
            async token =>
            {
                var r = await _mediador.Send(new ConsultarLibroDiario(d, h), token);
                if (!r.EsExitoso)
                    throw new InvalidOperationException(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                if (r.Valor.Count == 0)
                    throw new InvalidOperationException("Sin movimientos en el rango.");
                return _reportes.LibroDiarioPdf([.. r.Valor], $"Libro diario {d:yyyy-MM-dd} a {h:yyyy-MM-dd}");
            }, ct);
    }

    [RelayCommand]
    private async Task GenerarLibroExcelAsync(CancellationToken ct)
    {
        if (!RangoLibroValido(out var d, out var h))
            return;

        await GenerarAsync($"Libro diario {d:yyyy-MM-dd} a {h:yyyy-MM-dd}",
            $"libro-{DateTime.Now:yyyyMMdd-HHmmss}.xlsx",
            async token =>
            {
                var r = await _mediador.Send(new ConsultarLibroDiario(d, h), token);
                if (!r.EsExitoso)
                    throw new InvalidOperationException(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                if (r.Valor.Count == 0)
                    throw new InvalidOperationException("Sin movimientos en el rango.");
                return _reportes.LibroExcel([.. r.Valor]);
            }, ct);
    }

    [RelayCommand]
    private async Task GenerarBalancePdfAsync(CancellationToken ct)
    {
        if (!PeriodoBalanceValido())
            return;

        var anio = Anio;
        var mes = Mes;
        await GenerarAsync($"Balance {anio}-{mes:D2}",
            $"balance-{anio}{mes:D2}-{DateTime.Now:HHmmss}.pdf",
            async token =>
            {
                var r = await _mediador.Send(new ConsultarBalanceComprobacion(anio, mes), token);
                if (!r.EsExitoso)
                    throw new InvalidOperationException(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                if (r.Valor.Count == 0)
                    throw new InvalidOperationException("Sin saldos en el período.");
                return _reportes.BalancePdf([.. r.Valor], $"Balance de comprobación {anio}-{mes:D2}");
            }, ct);
    }

    [RelayCommand]
    private async Task GenerarBalanceExcelAsync(CancellationToken ct)
    {
        if (!PeriodoBalanceValido())
            return;

        var anio = Anio;
        var mes = Mes;
        await GenerarAsync($"Balance {anio}-{mes:D2}",
            $"balance-{anio}{mes:D2}-{DateTime.Now:HHmmss}.xlsx",
            async token =>
            {
                var r = await _mediador.Send(new ConsultarBalanceComprobacion(anio, mes), token);
                if (!r.EsExitoso)
                    throw new InvalidOperationException(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                if (r.Valor.Count == 0)
                    throw new InvalidOperationException("Sin saldos en el período.");
                return _reportes.BalanceExcel([.. r.Valor]);
            }, ct);
    }

    [RelayCommand]
    private async Task GenerarCarteraPdfAsync(CancellationToken ct)
    {
        await GenerarAsync("Cartera vencida al corte",
            $"cartera-vencida-{DateTime.Now:yyyyMMdd-HHmmss}.pdf",
            async token =>
            {
                var r = await _mediador.Send(new ListarCarteraVencida(), token);
                if (!r.EsExitoso)
                    throw new InvalidOperationException(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return _reportes.CarteraVencidaPdf([.. r.Valor], "Reporte de Cartera Vencida al Corte");
            }, ct);
    }

    private async Task GenerarAsync(
        string titulo,
        string nombreArchivo,
        Func<CancellationToken, Task<byte[]>> generar,
        CancellationToken ct)
    {
        try
        {
            Ocupado = true;
            BusyMessage = $"Generando {titulo}...";
            var contenido = await generar(ct);
            var ruta = await GuardadorReportes.GuardarYAbrirAsync(contenido, nombreArchivo, ct);
            _navigationStore?.ShowSuccess($"{titulo} exportado en:\n{ruta}", "Reporte Generado");
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore?.ShowError($"Error al generar reporte: {ex.Message}");
        }
        finally
        {
            Ocupado = false;
        }
    }
}
