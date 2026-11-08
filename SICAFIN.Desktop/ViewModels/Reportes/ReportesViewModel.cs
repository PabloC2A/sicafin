using System.Threading.Tasks;
using System.Threading;
using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Consultas;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Application.Reporting;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.Services;
using SICAFIN.Domain.Common;

namespace SICAFIN.Desktop.ViewModels.Reportes;

/// <summary>
/// Catálogo de reportes (equivale al reports catalog de Mifos, solo con los
/// generadores existentes): libro diario, balance y cartera vencida en
/// PDF/Excel. Todo se guarda en Descargas y se abre al generar.
/// </summary>
public sealed partial class ReportesViewModel : ViewModelBase
{
    private readonly IMediator _mediador;
    private readonly IServicioReportes _reportes;
    private readonly NavigationStore _navigationStore;

    [ObservableProperty]
    private DateTime? _desde;

    [ObservableProperty]
    private DateTime? _hasta;

    [ObservableProperty]
    private int _anio;

    [ObservableProperty]
    private int _mes;

    public ReportesViewModel(IMediator mediador, IServicioReportes reportes, NavigationStore navigationStore, IFechaOperativa fecha)
    {
        BusyMessage = "Generando reporte...";
        Hasta = fecha.Ahora.Date;
        Desde = new DateTime(Hasta.Value.Year, Hasta.Value.Month, 1);
        Anio = fecha.Hoy.Year;
        Mes = fecha.Hoy.Month;
        _navigationStore = navigationStore;
        _mediador = mediador;
        _reportes = reportes;
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HayErrorGeneracion))]
    private string? _errorGeneracion;

    public bool HayErrorGeneracion => !string.IsNullOrWhiteSpace(ErrorGeneracion);

    [ObservableProperty] private bool _desdeInvalida;
    [ObservableProperty] private bool _hastaInvalida;

    private bool RangoLibroValido(out DateOnly d, out DateOnly h)
    {
        d = default;
        h = default;
        if (DesdeInvalida || HastaInvalida)
        {
            ErrorGeneracion = "Corrija las fechas antes de generar el reporte.";
            return false;
        }
        if (Desde is null || Hasta is null)
        {
            ErrorGeneracion = "Elija el período a consultar.";
            _navigationStore.MostrarError(ErrorGeneracion);
            return false;
        }

        if (Desde > Hasta)
        {
            ErrorGeneracion = "La fecha inicial no puede ser mayor a la final.";
            _navigationStore.MostrarError(ErrorGeneracion);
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
            ErrorGeneracion = "Elija un año y mes válidos.";
            _navigationStore.MostrarError(ErrorGeneracion);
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
            GuardadorReportes.NombreUnico("libro", "pdf"),
            async token =>
            {
                var r = await _mediador.Send(new ConsultarLibroDiario(d, h), token);
                if (!r.EsExitoso)
                    return Resultado<byte[]>.Fallido(r.Errores);
                if (r.Valor.Count == 0)
                    return DomainError.BusinessRule("Sin movimientos en el período.");
                return _reportes.LibroDiarioPdf([.. r.Valor], $"Libro diario {d:yyyy-MM-dd} a {h:yyyy-MM-dd}");
            }, ct);
    }

    [RelayCommand]
    private async Task GenerarLibroExcelAsync(CancellationToken ct)
    {
        if (!RangoLibroValido(out var d, out var h))
            return;

        await GenerarAsync($"Libro diario {d:yyyy-MM-dd} a {h:yyyy-MM-dd}",
            GuardadorReportes.NombreUnico("libro", "xlsx"),
            async token =>
            {
                var r = await _mediador.Send(new ConsultarLibroDiario(d, h), token);
                if (!r.EsExitoso)
                    return Resultado<byte[]>.Fallido(r.Errores);
                if (r.Valor.Count == 0)
                    return DomainError.BusinessRule("Sin movimientos en el período.");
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
            GuardadorReportes.NombreUnico($"balance-{anio}{mes:D2}", "pdf"),
            async token =>
            {
                var r = await _mediador.Send(new ConsultarBalanceComprobacion(anio, mes), token);
                if (!r.EsExitoso)
                    return Resultado<byte[]>.Fallido(r.Errores);
                if (r.Valor.Count == 0)
                    return DomainError.BusinessRule("Sin saldos en el período.");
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
            GuardadorReportes.NombreUnico($"balance-{anio}{mes:D2}", "xlsx"),
            async token =>
            {
                var r = await _mediador.Send(new ConsultarBalanceComprobacion(anio, mes), token);
                if (!r.EsExitoso)
                    return Resultado<byte[]>.Fallido(r.Errores);
                if (r.Valor.Count == 0)
                    return DomainError.BusinessRule("Sin saldos en el período.");
                return _reportes.BalanceExcel([.. r.Valor]);
            }, ct);
    }

    [RelayCommand]
    private async Task GenerarCarteraPdfAsync(CancellationToken ct)
    {
        await GenerarAsync("Cartera vencida al corte",
            GuardadorReportes.NombreUnico("cartera-vencida", "pdf"),
            async token =>
            {
                var r = await _mediador.Send(new ListarCarteraVencida(), token);
                if (!r.EsExitoso)
                    return Resultado<byte[]>.Fallido(r.Errores);
                return _reportes.CarteraVencidaPdf([.. r.Valor], "Reporte de Cartera Vencida al Corte");
            }, ct);
    }

    private async Task GenerarAsync(
        string titulo,
        string nombreArchivo,
        Func<CancellationToken, Task<Resultado<byte[]>>> generar,
        CancellationToken ct)
    {
        ErrorGeneracion = null;
        await EjecutarOperacionAsync(async () =>
        {
            BusyMessage = $"Generando {titulo}...";
            var contenido = await generar(ct);
            if (!contenido.EsExitoso)
            {
                ErrorGeneracion = "No se pudo generar el reporte. Revise el aviso para conocer el detalle.";
                _navigationStore.MostrarErrores(contenido.Errores, "No se pudo generar el reporte");
                return;
            }

            var ruta = await GuardadorReportes.GuardarYAbrirAsync(contenido.Valor, nombreArchivo, ct);
            _navigationStore.MostrarExito($"{titulo} exportado en:\n{ruta}", "Reporte Generado");
        }, ex =>
        {
            ErrorGeneracion = "No se pudo generar o abrir el reporte. Intente nuevamente.";
            _navigationStore.MostrarErrorInesperado(ex, "Error al generar reporte");
        });
    }
}
