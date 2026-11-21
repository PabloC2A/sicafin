using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Application.Contabilidad.Consultas;
using SICAFIN.Application.Contabilidad.Dtos;
using SICAFIN.Application.Reporting;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Pagination;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Contabilidad;

/// <summary>
/// Libro diario por rango de fechas con reverso motivado de asientos.
/// </summary>
public sealed partial class LibroDiarioViewModel : PagedViewModelBase<LineaDiarioDto>
{
    private long _revisionContexto;
    private Func<bool> CapturarContexto()
    {
        var vida = TokenVida; var version = _sesion.Version; var revision = _revisionContexto;
        return () => !vida.IsCancellationRequested && version == _sesion.Version && revision == _revisionContexto;
    }

    private Task<T> EnviarAsync<T>(IRequest<T> solicitud, CancellationToken ct)
        => SolicitudVigente.EnviarAsync(_mediador, solicitud, _sesion, CapturarContexto(), TokenVida, ct);

    private IAsyncRelayCommand CrearConfirmacionVigente(Func<CancellationToken, Task> ejecutar)
    {
        var vigente = CapturarContexto(); var asiento = Seleccionada?.AsientoId;
        return ConfirmacionVigente.Crear(_sesion, ejecutar, () => vigente() && !IsBusy && asiento == Seleccionada?.AsientoId, TokenVida);
    }

    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly IServicioReportes _reportes;
    private readonly IExportadorReportes _exportador;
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

    private DateTime? _desdeConsultado;
    private DateTime? _hastaConsultado;
    private bool _consultaFallida;

    public string PeriodoConsultado => _desdeConsultado is null
        ? "Consulte un período para ver sus movimientos."
        : $"Período consultado: {_desdeConsultado:dd/MM/yyyy} – {_hastaConsultado:dd/MM/yyyy}";
    public bool HayConsulta => _desdeConsultado is not null;
    public bool HayBusqueda => !string.IsNullOrWhiteSpace(SearchText);
    public bool MostrarResultados => _desdeConsultado is not null && TotalItems > 0;
    public bool MostrarVacio => !IsBusy && !_consultaFallida && _desdeConsultado is not null && TotalItems == 0;
    public bool ConsultaFallida => !IsBusy && _consultaFallida;
    public string TituloVacio => HayBusqueda ? "Sin coincidencias" : "Sin movimientos en este período";
    public string MensajeVacio => HayBusqueda
        ? "Pruebe otro detalle, código de cuenta o tipo, o limpie la búsqueda."
        : "Cambie las fechas y vuelva a consultar.";
    public string ContextoSeleccion => Seleccionada is null
        ? "Seleccione una fila de la tabla para identificar el registro."
        : $"Registro N° {Seleccionada.Numero} · {Seleccionada.Fecha:dd/MM/yyyy} · {Seleccionada.Detalle}";

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName is nameof(SearchText) or nameof(TotalItems) or nameof(IsBusy))
            NotificarEstadoConsulta();
    }

    private void NotificarEstadoConsulta()
    {
        OnPropertyChanged(nameof(PeriodoConsultado));
        OnPropertyChanged(nameof(HayConsulta));
        OnPropertyChanged(nameof(HayBusqueda));
        OnPropertyChanged(nameof(MostrarResultados));
        OnPropertyChanged(nameof(MostrarVacio));
        OnPropertyChanged(nameof(ConsultaFallida));
        OnPropertyChanged(nameof(TituloVacio));
        OnPropertyChanged(nameof(MensajeVacio));
        ReversarCommand.NotifyCanExecuteChanged();
        ExportarPdfCommand.NotifyCanExecuteChanged();
    }

    partial void OnSeleccionadaChanged(LineaDiarioDto? value)
    {
        OnPropertyChanged(nameof(ContextoSeleccion));
        ReversarCommand.NotifyCanExecuteChanged();
    }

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

    [ObservableProperty] private bool _desdeInvalida;
    [ObservableProperty] private bool _hastaInvalida;
    partial void OnDesdeInvalidaChanged(bool value) => ConsultarCommand.NotifyCanExecuteChanged();
    partial void OnHastaInvalidaChanged(bool value) => ConsultarCommand.NotifyCanExecuteChanged();

    private bool PuedeConsultar() =>
        !DesdeInvalida && !HastaInvalida && ObtenerError(nameof(Desde)) is null && ObtenerError(nameof(Hasta)) is null;

    private bool PuedeReversar() => PuedeOperarDiario && Seleccionada is { AsientoId: not null, EsManual: true, EsReversado: false } && Diario.Contains(Seleccionada)
        && ObtenerError(nameof(MotivoReverso)) is null;
    private bool PuedeOperarDiario => !IsBusy && !_consultaFallida && _sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.ContabilidadRegistrar);
    private bool PuedeExportar() => !IsBusy && !_consultaFallida && Diario.Count > 0;

    private bool ValidarRango()
    {
        return ValidarRangoFechas(Desde, Hasta, nameof(Desde), nameof(Hasta)) && !DesdeInvalida && !HastaInvalida;
    }

    private bool ValidarMotivo()
    {
        bool valido = !string.IsNullOrWhiteSpace(MotivoReverso) && MotivoReverso.Trim().Length <= 200;
        string? error = string.IsNullOrWhiteSpace(MotivoReverso)
            ? "Indique por qué se anula."
            : MotivoReverso.Trim().Length > 200
                ? "El motivo no puede superar 200 caracteres."
                : null;
        AsignarError(nameof(MotivoReverso), error);
        return valido;
    }

    public LibroDiarioViewModel(IMediator mediador, SesionActual sesion, IServicioReportes reportes, NavigationStore navigationStore, IFechaOperativa fecha, IExportadorReportes? exportador = null)
    {
        BusyMessage = "Consultando libro diario...";
        Hasta = fecha.Ahora.Date;
        Desde = new DateTime(Hasta.Value.Year, Hasta.Value.Month, 1);
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
        _reportes = reportes;
        _exportador = exportador ?? new ExportadorReportes();
        IniciarCarga(ConsultarAsync, _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand]
    private void AplicarFiltro()
    {
        CurrentPage = 1;
        UpdatePagination();
    }

    [RelayCommand]
    private void LimpiarFiltros()
    {
        SearchText = string.Empty;
    }

    [RelayCommand(CanExecute = nameof(PuedeConsultar))]
    private async Task ConsultarAsync(CancellationToken ct)
    {
        _revisionContexto++;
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
            if (!await CargaColecciones.CargarAsync(Diario, token => EnviarAsync(new ConsultarLibroDiario(d, h), token), _navigationStore, ct))
            {
                _consultaFallida = true;
                NotificarEstadoConsulta();
                return;
            }

            _desdeConsultado = desde;
            _hastaConsultado = hasta;
            _consultaFallida = false;
            Seleccionada = null;
            CurrentPage = 1;
            OnPropertyChanged(nameof(TotalDebe));
            OnPropertyChanged(nameof(TotalHaber));
            UpdatePagination();
            NotificarEstadoConsulta();
        }, ex =>
        {
            _consultaFallida = true;
            NotificarEstadoConsulta();
            _navigationStore.MostrarErrorInesperado(ex);
        });
    }

    [RelayCommand(CanExecute = nameof(PuedeReversar))]
    private async Task ReversarAsync(CancellationToken ct)
    {
        if (Seleccionada is not { AsientoId: { } id } seleccion)
        {
            _navigationStore.MostrarError("Elija un registro para anular.");
            return;
        }

        if (!ValidarMotivo())
        {
            ReversarCommand.NotifyCanExecuteChanged();
            return;
        }

        if (!PuedeReversar()) return;
        var usuario = _sesion.UsuarioId; var registrado = false;
        var motivo = MotivoReverso.Trim();
        var lineasAsiento = Diario.Where(linea => linea.AsientoId == id).ToList();
        decimal totalDebe = lineasAsiento.Count > 0 ? lineasAsiento.Sum(linea => linea.Debe) : seleccion.Debe;
        decimal totalHaber = lineasAsiento.Count > 0 ? lineasAsiento.Sum(linea => linea.Haber) : seleccion.Haber;
        string numero = seleccion.Numero.ToString(CultureInfo.InvariantCulture);
        string detalle = seleccion.Detalle;
        _navigationStore.ShowConfirmation(
            title: "Anulación de registro",
            message: $"¿Anular el registro N° {numero}? Se creará un asiento contrario por el registro completo.",
            confirmText: "Anular",
            confirmCommand: CrearConfirmacionVigente(async token =>
            {
                if (registrado || !PuedeOperarDiario || usuario != _sesion.UsuarioId || !Diario.Any(l => l.AsientoId == id)) return;
                await EjecutarReversoAsync(id, motivo, () => registrado = true, token);
            }),
            isDanger: true,
            details:
            [
                ("Registro N°:", numero),
                ("Fecha:", seleccion.Fecha.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)),
                ("Detalle:", detalle),
                ("Total debe:", $"$ {totalDebe:N2}"),
                ("Total haber:", $"$ {totalHaber:N2}"),
                ("Motivo:", motivo),
            ]);
        await Task.CompletedTask;
    }

    [RelayCommand(CanExecute = nameof(PuedeExportar))]
    private async Task ExportarPdfAsync(CancellationToken ct)
    {
        if (IsBusy || TokenVida.IsCancellationRequested) return;
        using var ligada = CancellationTokenSource.CreateLinkedTokenSource(ct, TokenVida);
        ct = ligada.Token;
        var contexto = CapturarContexto();
        bool Vigente() => !ct.IsCancellationRequested && contexto();
        if (!PuedeExportar())
        {
            _navigationStore.MostrarError("Nada por exportar. Consulte primero un rango con movimientos.");
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            var lineas = Diario.ToArray();
            var titulo = $"Libro diario {_desdeConsultado:yyyy-MM-dd} a {_hastaConsultado:yyyy-MM-dd}";
            var pdf = await Task.Run(() => _reportes.LibroDiarioPdf(lineas, titulo), ct);
            if (!Vigente()) return;

            var ruta = await _exportador.GuardarYAbrirAsync(
                pdf, GuardadorReportes.NombreUnico("libro", "pdf"), ct);
            if (!Vigente()) return;
            _navigationStore.MostrarExito($"Movimientos exportados en:\n{ruta}", "Reporte generado");
        }, ex => { if (Vigente()) _navigationStore.MostrarErrorInesperado(ex, "Error al exportar PDF"); }, mensaje: "Generando movimientos en PDF...");
    }

    private async Task EjecutarReversoAsync(Guid asientoId, string motivo, Action alRegistrar, CancellationToken ct)
    {
        _navigationStore.CloseModal();

        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = _sesion.UsuarioId;
            var r = await EnviarAsync(new ReversarAsiento(asientoId, motivo, usuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            alRegistrar();
            _navigationStore.MostrarExito($"Registro {r.Valor} anulado.");
            MotivoReverso = string.Empty;
            await ConsultarAsync(ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Anulando registro...");
    }
}
