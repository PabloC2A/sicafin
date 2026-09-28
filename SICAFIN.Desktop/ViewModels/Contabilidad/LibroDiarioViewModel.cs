using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Common;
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
public sealed partial class LibroDiarioViewModel : PagedViewModelBase<LineaDiarioDto>
{
    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly IServicioReportes _reportes;
    private readonly NavigationStore _navigationStore;

    [ObservableProperty]
    private DateTime? _desde;

    [ObservableProperty]
    private DateTime? _hasta;

    [ObservableProperty]
    private LineaDiarioDto? _seleccionada;

    [ObservableProperty]
    private string _motivoReverso = string.Empty;

    public ObservableCollection<LineaDiarioDto> Diario { get; } = [];

    public decimal TotalDebe => Diario.Sum(l => l.Debe);
    public decimal TotalHaber => Diario.Sum(l => l.Haber);

    /// <summary>
    /// El diario se pagina en memoria (DisplayedItems): la fuente completa
    /// queda en <see cref="Diario"/> para los totales y el PDF.
    /// </summary>
    protected override IEnumerable<LineaDiarioDto> FilterItems(string search)
    {
        if (string.IsNullOrWhiteSpace(search))
        {
            return Diario;
        }

        var filtro = search.Trim();
        return Diario.Where(l =>
            l.Detalle.Contains(filtro, StringComparison.OrdinalIgnoreCase) ||
            l.CuentaCodigo.Contains(filtro, StringComparison.OrdinalIgnoreCase) ||
            l.Tipo.Contains(filtro, StringComparison.OrdinalIgnoreCase));
    }

    partial void OnDesdeChanged(DateTime? value)
    {
        RevalidarSiTieneError(nameof(Desde), ValidarRango);
        RevalidarSiTieneError(nameof(Hasta), ValidarRango);
        ConsultarCommand.NotifyCanExecuteChanged();
    }

    partial void OnHastaChanged(DateTime? value)
    {
        RevalidarSiTieneError(nameof(Desde), ValidarRango);
        RevalidarSiTieneError(nameof(Hasta), ValidarRango);
        ConsultarCommand.NotifyCanExecuteChanged();
    }

    partial void OnMotivoReversoChanged(string value)
    {
        RevalidarSiTieneError(nameof(MotivoReverso), ValidarMotivo);
        ReversarCommand.NotifyCanExecuteChanged();
    }

    private bool PuedeConsultar() =>
        ObtenerError(nameof(Desde)) is null && ObtenerError(nameof(Hasta)) is null;

    private bool PuedeReversar() => ObtenerError(nameof(MotivoReverso)) is null;

    private bool ValidarRango()
    {
        if (Desde is null || Hasta is null)
        {
            AsignarError(nameof(Desde), Desde is null ? "Seleccione la fecha inicial." : null);
            AsignarError(nameof(Hasta), Hasta is null ? "Seleccione la fecha final." : null);
            return false;
        }

        if (Desde > Hasta)
        {
            AsignarError(nameof(Desde), "La fecha inicial no puede ser posterior a la final.");
            AsignarError(nameof(Hasta), null);
            return false;
        }

        AsignarError(nameof(Desde), null);
        AsignarError(nameof(Hasta), null);
        return true;
    }

    private bool ValidarMotivo()
    {
        bool valido = !string.IsNullOrWhiteSpace(MotivoReverso);
        AsignarError(nameof(MotivoReverso), valido ? null : "El motivo del reverso es obligatorio.");
        return valido;
    }

    public LibroDiarioViewModel(IMediator mediador, SesionActual sesion, IServicioReportes reportes, NavigationStore navigationStore, IFechaOperativa fecha)
    {
        BusyMessage = "Consultando libro diario...";
        Hasta = fecha.Ahora.Date;
        Desde = new DateTime(Hasta.Value.Year, Hasta.Value.Month, 1);
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
        _reportes = reportes;
        IniciarCarga(ConsultarAsync, _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand(CanExecute = nameof(PuedeConsultar))]
    private async Task ConsultarAsync(CancellationToken ct)
    {
        if (!ValidarRango())
        {
            ConsultarCommand.NotifyCanExecuteChanged();
            return;
        }

        var desde = Desde;
        var hasta = Hasta;
        if (desde is null || hasta is null)
        {
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            var d = DateOnly.FromDateTime(desde.Value.Date);
            var h = DateOnly.FromDateTime(hasta.Value.Date);
            var r = await _mediador.Send(new ConsultarLibroDiario(d, h), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            Diario.Clear();
            foreach (var l in r.Valor)
            {
                Diario.Add(l);
            }

            OnPropertyChanged(nameof(TotalDebe));
            OnPropertyChanged(nameof(TotalHaber));
            UpdatePagination();
        }, _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand(CanExecute = nameof(PuedeReversar))]
    private async Task ReversarAsync(CancellationToken ct)
    {
        if (Seleccionada?.AsientoId is not { } id)
        {
            _navigationStore.ShowError("Seleccione una línea del diario para reversar.");
            return;
        }

        if (!ValidarMotivo())
        {
            ReversarCommand.NotifyCanExecuteChanged();
            return;
        }

        var motivo = MotivoReverso.Trim();
        _navigationStore.ShowConfirmation(
            title: "Reverso de asiento",
            message: $"¿Confirma reversar el asiento N° {Seleccionada.Numero}? Se publica el asiento espejo.",
            confirmText: "Reversar",
            confirmCommand: new AsyncRelayCommand(async token => await EjecutarReversoAsync(id, motivo, token)),
            isDanger: true,
            details:
            [
                ("Asiento N°:", Seleccionada.Numero.ToString(CultureInfo.InvariantCulture)),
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
            _navigationStore.ShowError("Nada por exportar. Consulte primero un rango con movimientos.");
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            var pdf = _reportes.LibroDiarioPdf(
                [.. Diario], $"Libro diario {Desde:yyyy-MM-dd} a {Hasta:yyyy-MM-dd}");
            var ruta = await GuardadorReportes.GuardarYAbrirAsync(
                pdf, GuardadorReportes.NombreUnico("libro", "pdf"), ct);
            _navigationStore.ShowSuccess($"Libro diario exportado en:\n{ruta}", "Reporte Generado");
        }, ex => _navigationStore.MostrarErrorInesperado(ex, "Error al exportar PDF"), mensaje: "Generando libro diario en PDF...", tragarCancelacion: false);
    }

    private async Task EjecutarReversoAsync(Guid asientoId, string motivo, CancellationToken ct)
    {
        _navigationStore.CloseModal();

        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = _sesion.UsuarioId;
            var r = await _mediador.Send(new ReversarAsiento(asientoId, motivo, usuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.ShowSuccess($"Reverso {r.Valor} publicado.");
            MotivoReverso = string.Empty;
            await ConsultarAsync(ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Publicando reverso...");
    }
}
