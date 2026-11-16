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
    private readonly SesionActual _sesion;
    private Task<T> EnviarAsync<T>(IRequest<T> solicitud, CancellationToken ct)
        => SolicitudVigente.EnviarAsync(_mediador, solicitud, _sesion, () => true, TokenVida, ct);

    private readonly IMediator _mediador;
    private readonly IServicioReportes _reportes;
    private readonly IExportadorReportes _exportador;
    private readonly NavigationStore _navigationStore;

    [ObservableProperty]
    private DateTime? _desde;

    [ObservableProperty]
    private DateTime? _hasta;

    [ObservableProperty]
    private int _anio;

    [ObservableProperty]
    private int _mes;

    public ReportesViewModel(IMediator mediador, IServicioReportes reportes, NavigationStore navigationStore, IFechaOperativa fecha, SesionActual? sesion = null, IExportadorReportes? exportador = null)
    {
        BusyMessage = "Generando reporte...";
        Hasta = fecha.Ahora.Date;
        Desde = new DateTime(Hasta.Value.Year, Hasta.Value.Month, 1);
        Anio = fecha.Hoy.Year;
        Mes = fecha.Hoy.Month;
        _sesion = sesion ?? new SesionActual();
        _navigationStore = navigationStore;
        _mediador = mediador;
        _reportes = reportes;
        _exportador = exportador ?? new ExportadorReportes();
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

    [RelayCommand] private Task GenerarLibroPdfAsync(CancellationToken ct) => GenerarLibroAsync(false, ct);
    [RelayCommand] private Task GenerarLibroExcelAsync(CancellationToken ct) => GenerarLibroAsync(true, ct);
    [RelayCommand] private Task GenerarBalancePdfAsync(CancellationToken ct) => GenerarBalanceAsync(false, ct);
    [RelayCommand] private Task GenerarBalanceExcelAsync(CancellationToken ct) => GenerarBalanceAsync(true, ct);

    private async Task GenerarLibroAsync(bool excel, CancellationToken ct)
    {
        if (IsBusy || TokenVida.IsCancellationRequested || !RangoLibroValido(out var d, out var h)) return;
        var titulo = $"Libro diario {d:yyyy-MM-dd} a {h:yyyy-MM-dd}";
        await GenerarAsync(titulo, GuardadorReportes.NombreUnico("libro", excel ? "xlsx" : "pdf"), async token =>
        {
            var r = await EnviarAsync(new ConsultarLibroDiario(d, h), token);
            if (!r.EsExitoso) return Resultado<byte[]>.Fallido(r.Errores);
            if (r.Valor.Count == 0) return DomainError.BusinessRule("Sin movimientos en el período.");
            return excel ? _reportes.LibroExcel([.. r.Valor]) : _reportes.LibroDiarioPdf([.. r.Valor], titulo);
        }, ct);
    }

    private async Task GenerarBalanceAsync(bool excel, CancellationToken ct)
    {
        if (IsBusy || TokenVida.IsCancellationRequested || !PeriodoBalanceValido()) return;
        var anio = Anio; var mes = Mes;
        await GenerarAsync($"Balance {anio}-{mes:D2}", GuardadorReportes.NombreUnico($"balance-{anio}{mes:D2}", excel ? "xlsx" : "pdf"), async token =>
        {
            var r = await EnviarAsync(new ConsultarBalanceComprobacion(anio, mes), token);
            if (!r.EsExitoso) return Resultado<byte[]>.Fallido(r.Errores);
            if (r.Valor.Count == 0) return DomainError.BusinessRule("Sin saldos en el período.");
            return excel ? _reportes.BalanceExcel([.. r.Valor]) : _reportes.BalancePdf([.. r.Valor], $"Balance de comprobación {anio}-{mes:D2}");
        }, ct);
    }

    [RelayCommand]
    private async Task GenerarCarteraPdfAsync(CancellationToken ct)
    {
        await GenerarAsync("Cartera vencida al corte",
            GuardadorReportes.NombreUnico("cartera-vencida", "pdf"),
            async token =>
            {
                var r = await EnviarAsync(new ListarCarteraVencida(), token);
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
        if (IsBusy || TokenVida.IsCancellationRequested) return;
        using var ligada = CancellationTokenSource.CreateLinkedTokenSource(ct, TokenVida);
        var version = _sesion.Version;
        bool Vigente() => !ligada.IsCancellationRequested && version == _sesion.Version;
        ct = ligada.Token;
        ErrorGeneracion = null;
        await EjecutarOperacionAsync(async () =>
        {
            BusyMessage = $"Generando {titulo}...";
            var contenido = await generar(ct);
            ct.ThrowIfCancellationRequested();
            if (!Vigente()) return;
            if (!contenido.EsExitoso)
            {
                ErrorGeneracion = "No se pudo generar el reporte. Revise el aviso para conocer el detalle.";
                _navigationStore.MostrarErrores(contenido.Errores, "No se pudo generar el reporte");
                return;
            }

            var ruta = await _exportador.GuardarYAbrirAsync(contenido.Valor, nombreArchivo, ct);
            if (!Vigente()) return;
            _navigationStore.MostrarExito($"{titulo} exportado en:\n{ruta}", "Reporte Generado");
        }, ex =>
        {
            if (!Vigente()) return;
            ErrorGeneracion = "No se pudo generar o abrir el reporte. Intente nuevamente.";
            _navigationStore.MostrarErrorInesperado(ex, "Error al generar reporte");
        });
    }
}
