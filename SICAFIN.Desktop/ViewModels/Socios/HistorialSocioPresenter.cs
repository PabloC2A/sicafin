using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Input;
using SICAFIN.Desktop.Presentation.Pagination;
using System.Text.RegularExpressions;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;

namespace SICAFIN.Desktop.ViewModels.Socios;

/// <summary>Estado, consulta, filtros y paginación de la pestaña de actividad de un socio.</summary>
public sealed partial class HistorialSocioPresenter : ObservableObject, IPaginable
{
    private readonly IMediator _mediador;
    private readonly SesionActual? _sesion;
    private readonly NavigationStore _navigationStore;
    private readonly Func<Guid?> _socioActual;
    private readonly Func<CancellationToken> _tokenVida;
    private bool _verTodoHistorial;
    private int _paginaHistorial = 1;
    private int _totalHistorial;
    private bool _cargandoHistorial;
    private CancellationTokenSource? _consultaActual;
    private long _revisionConsulta;

    [ObservableProperty] private DateTime? _historialDesde;
    [ObservableProperty] private DateTime? _historialHasta;
    [ObservableProperty] private string? _errorHistorial;
    [ObservableProperty] private bool _desdeInvalida;
    [ObservableProperty] private bool _hastaInvalida;
    [ObservableProperty] private int _reinicioVersion;

    public bool MostrarPaginacionHistorial => !_verTodoHistorial;
    public bool PuedeConsultarHistorial => !_cargandoHistorial;
    public ObservableCollection<ActividadSocioFila> ActividadSocio { get; } = [];
    public bool HayHistorialAnterior => !_cargandoHistorial && _paginaHistorial > 1;
    public bool HayHistorialSiguiente => !_cargandoHistorial && _paginaHistorial * 8 < _totalHistorial;
    public string ResumenPaginaHistorial => $"Página {_paginaHistorial} · {_totalHistorial} registros";

    public int CurrentPage => _paginaHistorial;
    public int TotalPages => Math.Max(1, (int)Math.Ceiling(_totalHistorial / 8d));
    public int TotalItems => _totalHistorial;
    public int ShowingFrom => ActividadSocio.Count == 0 ? 0 : (_paginaHistorial - 1) * 8 + 1;
    public int ShowingTo => ActividadSocio.Count == 0 ? 0 : Math.Min(_totalHistorial, ShowingFrom + ActividadSocio.Count - 1);
    public IEnumerable<int> PageNumbers
    {
        get
        {
            var fin = Math.Min(TotalPages, Math.Max(CurrentPage + 2, 5));
            return Enumerable.Range(Math.Max(1, fin - 4), Math.Min(fin, 5));
        }
    }
    ICommand IPaginable.PreviousPageCommand => HistorialAnteriorCommand;
    ICommand IPaginable.NextPageCommand => HistorialSiguienteCommand;
    ICommand IPaginable.GoToPageCommand => IrAPaginaCommand;

    [RelayCommand(CanExecute = nameof(PuedeIrAPagina))]
    private async Task IrAPaginaAsync(int pagina)
    {
        if (!PuedeIrAPagina(pagina)) return;
        _paginaHistorial = pagina;
        await CargarHistorialAsync();
    }

    private bool PuedeIrAPagina(int pagina) => !_cargandoHistorial && !_verTodoHistorial && pagina >= 1 && pagina <= TotalPages;

    public HistorialSocioPresenter(IMediator mediador, NavigationStore navegacion,
        Func<Guid?> socioActual, Func<CancellationToken> tokenVida, SesionActual? sesion = null)
    {
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navegacion;
        _socioActual = socioActual;
        _tokenVida = tokenVida;
    }

    [RelayCommand]
    private async Task ConsultarHistorialAsync()
    {
        _verTodoHistorial = false;
        _paginaHistorial = 1;
        await CargarHistorialAsync();
    }

    [RelayCommand]
    private async Task TodoHistorialAsync()
    {
        ReinicioVersion++;
        DesdeInvalida = false;
        HastaInvalida = false;
        _verTodoHistorial = true;
        _paginaHistorial = 1;
        HistorialDesde = null;
        HistorialHasta = null;
        await CargarHistorialAsync();
    }

    [RelayCommand]
    private async Task LimpiarHistorialAsync()
    {
        ReinicioVersion++;
        DesdeInvalida = false;
        HastaInvalida = false;
        HistorialDesde = null;
        HistorialHasta = null;
        await ConsultarHistorialAsync();
    }

    [RelayCommand(CanExecute = nameof(HayHistorialAnterior))]
    private async Task HistorialAnteriorAsync()
    {
        if (!HayHistorialAnterior) return;
        _paginaHistorial--;
        await CargarHistorialAsync();
    }

    [RelayCommand(CanExecute = nameof(HayHistorialSiguiente))]
    private async Task HistorialSiguienteAsync()
    {
        if (!HayHistorialSiguiente) return;
        _paginaHistorial++;
        await CargarHistorialAsync();
    }

    public void ReiniciarParaSocio()
    {
        _revisionConsulta++;
        _consultaActual?.Cancel();
        _cargandoHistorial = false;
        ActividadSocio.Clear();
        _paginaHistorial = 1;
        _totalHistorial = 0;
        ErrorHistorial = null;
        NotificarHistorial();
    }

    private async Task CancelarConsultaAnteriorAsync(CancellationTokenSource? nueva = null)
    {
        var anterior = Interlocked.Exchange(ref _consultaActual, nueva);
        if (anterior is null) return;
        try { await anterior.CancelAsync(); }
        catch (ObjectDisposedException) { }
    }

    public async Task CargarHistorialAsync()
    {
        var socioActual = _socioActual();
        if (socioActual is null) return;
        if (DesdeInvalida || HastaInvalida)
        {
            _revisionConsulta++;
            _cargandoHistorial = false;
            ErrorHistorial = "Corrija las fechas antes de consultar el historial.";
            NotificarHistorial();
            await CancelarConsultaAnteriorAsync();
            return;
        }
        if (HistorialDesde is { } desde && HistorialHasta is { } hasta && desde.Date > hasta.Date)
        {
            _revisionConsulta++;
            _cargandoHistorial = false;
            ErrorHistorial = "La fecha inicial no puede ser posterior a la fecha final.";
            NotificarHistorial();
            await CancelarConsultaAnteriorAsync();
            return;
        }
        if (HistorialHasta?.Date == DateTime.MaxValue.Date)
        {
            _revisionConsulta++;
            _cargandoHistorial = false;
            ErrorHistorial = "La fecha final está fuera del rango permitido para esta consulta.";
            NotificarHistorial();
            await CancelarConsultaAnteriorAsync();
            return;
        }
        var socio = socioActual.Value;
        var revision = ++_revisionConsulta;
        using var consultaActual = CancellationTokenSource.CreateLinkedTokenSource(_tokenVida());
        var token = consultaActual.Token;
        _cargandoHistorial = true;
        ErrorHistorial = null;
        NotificarHistorial();
        await CancelarConsultaAnteriorAsync(consultaActual);
        try
        {
            var consulta = new ConsultarActividadSocio(socio,
                HistorialDesde?.Date.ToUniversalTime(), HistorialHasta?.Date.AddDays(1).ToUniversalTime(),
                _paginaHistorial, _verTodoHistorial ? null : 8);
            var resultado = _sesion is null ? await _mediador.Send(consulta, token)
                : await SolicitudVigente.EnviarAsync(_mediador, consulta, _sesion, () => _socioActual() == socio, _tokenVida(), token);
            if (token.IsCancellationRequested || revision != _revisionConsulta || _socioActual() != socio) return;
            ActividadSocio.Clear();
            if (!resultado.EsExitoso)
            {
                ErrorHistorial = "No se pudo consultar el historial. Revise las fechas y vuelva a intentar.";
                return;
            }
            _totalHistorial = resultado.Valor.Total;
            foreach (var actividad in resultado.Valor.Items)
            {
                var titulo = Regex.Replace(actividad.Accion, "([a-z])([A-Z])", "$1 $2");
                var fecha = DateTime.SpecifyKind(actividad.Fecha, DateTimeKind.Utc).ToLocalTime()
                    .ToString("dd/MM/yyyy HH:mm", CultureInfo.CurrentCulture);
                ActividadSocio.Add(new(titulo, fecha + " · " + actividad.Usuario, actividad.Resultado, actividad.Detalle));
            }
            if (_totalHistorial == 0) ErrorHistorial = "No hay actividad en el rango seleccionado.";
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            if (token.IsCancellationRequested || revision != _revisionConsulta || _socioActual() != socio) return;
            ErrorHistorial = "No se pudo consultar el historial.";
            _navigationStore.RegistrarErrorInesperado(ex, "Historial del socio");
        }
        finally
        {
            if (ReferenceEquals(_consultaActual, consultaActual)) _consultaActual = null;
            if (revision == _revisionConsulta)
            {
                _cargandoHistorial = false;
                NotificarHistorial();
            }
        }
    }

    private void NotificarHistorial()
    {
        OnPropertyChanged(nameof(PuedeConsultarHistorial));
        OnPropertyChanged(nameof(MostrarPaginacionHistorial));
        OnPropertyChanged(nameof(HayHistorialAnterior));
        OnPropertyChanged(nameof(HayHistorialSiguiente));
        OnPropertyChanged(nameof(ResumenPaginaHistorial));
        foreach (var nombre in new[] { nameof(CurrentPage), nameof(TotalPages), nameof(TotalItems), nameof(ShowingFrom), nameof(ShowingTo), nameof(PageNumbers) })
            OnPropertyChanged(nombre);
        HistorialAnteriorCommand.NotifyCanExecuteChanged();
        HistorialSiguienteCommand.NotifyCanExecuteChanged();
        IrAPaginaCommand.NotifyCanExecuteChanged();
    }
}
