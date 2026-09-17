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
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Application.Contabilidad.Consultas;
using SICAFIN.Application.Contabilidad.Dtos;
using SICAFIN.Application.Reporting;
using SICAFIN.Desktop.Navigation;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Contabilidad;

/// <summary>
/// Libro diario por rango de fechas con reverso motivado de asientos.
/// </summary>
public sealed partial class LibroDiarioViewModel : ViewModelBase, IBusyState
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
    private string _busyMessage = "Consultando libro diario...";

    [ObservableProperty]
    private DateTime? _desde = new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1);

    [ObservableProperty]
    private DateTime? _hasta = DateTime.Now;

    [ObservableProperty]
    private LineaDiarioDto? _seleccionada;

    [ObservableProperty]
    private string _motivoReverso = string.Empty;

    public ObservableCollection<LineaDiarioDto> Diario { get; } = [];

    public decimal TotalDebe => Diario.Sum(l => l.Debe);
    public decimal TotalHaber => Diario.Sum(l => l.Haber);

    public LibroDiarioViewModel(IMediator mediador, SesionActual sesion, IServicioReportes reportes)
    {
        _mediador = mediador;
        _sesion = sesion;
        _reportes = reportes;
        _ = ConsultarAsync(CancellationToken.None);
    }

    public LibroDiarioViewModel() : this(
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
        if (Desde is null || Hasta is null)
        {
            _navigationStore?.ShowError("Seleccione el rango de fechas a consultar.");
            return;
        }

        if (Desde > Hasta)
        {
            _navigationStore?.ShowError("La fecha inicial no puede ser posterior a la final.");
            return;
        }

        try
        {
            Ocupado = true;
            var d = DateOnly.FromDateTime(Desde.Value.Date);
            var h = DateOnly.FromDateTime(Hasta.Value.Date);
            var r = await _mediador.Send(new ConsultarLibroDiario(d, h), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            Diario.Clear();
            foreach (var l in r.Valor)
            {
                Diario.Add(l);
            }

            OnPropertyChanged(nameof(TotalDebe));
            OnPropertyChanged(nameof(TotalHaber));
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
    private async Task ReversarAsync(CancellationToken ct)
    {
        if (Seleccionada?.AsientoId is not { } id)
        {
            _navigationStore?.ShowError("Seleccione una línea del diario para reversar.");
            return;
        }

        if (string.IsNullOrWhiteSpace(MotivoReverso))
        {
            _navigationStore?.ShowError("El motivo del reverso es obligatorio.");
            return;
        }

        var motivo = MotivoReverso.Trim();
        _navigationStore?.ShowConfirmation(
            title: "Reverso de asiento",
            message: $"¿Confirma reversar el asiento N° {Seleccionada.Numero}? Se publica el asiento espejo.",
            confirmText: "Reversar",
            confirmCommand: new AsyncRelayCommand(async token => await EjecutarReversoAsync(id, motivo, token)),
            isDanger: true,
            details:
            [
                ("Asiento N°:", Seleccionada.Numero.ToString()),
                ("Detalle:", Seleccionada.Detalle),
                ("Motivo:", motivo),
            ]);
        await Task.CompletedTask;
    }

    [RelayCommand]
    private async Task ExportarPdfAsync(CancellationToken ct)
    {
        if (Diario.Count == 0)
        {
            _navigationStore?.ShowError("Nada por exportar. Consulte primero un rango con movimientos.");
            return;
        }

        try
        {
            Ocupado = true;
            BusyMessage = "Generando libro diario en PDF...";
            var pdf = _reportes.LibroDiarioPdf(
                [.. Diario], $"Libro diario {Desde:yyyy-MM-dd} a {Hasta:yyyy-MM-dd}");
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Sicafin", "reportes");
            Directory.CreateDirectory(dir);
            var ruta = Path.Combine(dir, $"libro-{DateTime.Now:yyyyMMdd-HHmmss}.pdf");
            await File.WriteAllBytesAsync(ruta, pdf, ct);
            _navigationStore?.ShowSuccess($"Libro diario exportado en:\n{ruta}", "Reporte Generado");
        }
        catch (Exception ex)
        {
            _navigationStore?.ShowError($"Error al exportar PDF: {ex.Message}");
        }
        finally
        {
            Ocupado = false;
        }
    }

    private async Task EjecutarReversoAsync(Guid asientoId, string motivo, CancellationToken ct)
    {
        _navigationStore?.CloseModal();

        try
        {
            Ocupado = true;
            BusyMessage = "Publicando reverso...";
            var usuarioId = _sesion?.UsuarioId ?? "admin";
            var r = await _mediador.Send(new ReversarAsiento(asientoId, motivo, usuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess($"Reverso {r.Valor} publicado.");
            MotivoReverso = string.Empty;
            await ConsultarAsync(ct);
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
}
