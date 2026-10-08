using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.RegularExpressions;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Desktop.Navigation.Services;

namespace SICAFIN.Desktop.ViewModels.Socios;

/// <summary>Estado, consulta, filtros y paginación de la pestaña de actividad de un socio.</summary>
public sealed partial class HistorialSocioPresenter : ObservableObject
{
    private readonly IMediator _mediador;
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

    public bool MostrarPaginacionHistorial => !_verTodoHistorial;
    public bool PuedeConsultarHistorial => !_cargandoHistorial;
    public ObservableCollection<ActividadSocioFila> ActividadSocio { get; } = [];
    public bool HayHistorialAnterior => !_cargandoHistorial && _paginaHistorial > 1;
    public bool HayHistorialSiguiente => !_cargandoHistorial && _paginaHistorial * 8 < _totalHistorial;
    public string ResumenPaginaHistorial => $"Página {_paginaHistorial} · {_totalHistorial} registros";

    public HistorialSocioPresenter(IMediator mediador, NavigationStore navegacion,
        Func<Guid?> socioActual, Func<CancellationToken> tokenVida)
    {
        _mediador = mediador;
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
        _verTodoHistorial = true;
        _paginaHistorial = 1;
        HistorialDesde = null;
        HistorialHasta = null;
        await CargarHistorialAsync();
    }

    [RelayCommand]
    private async Task LimpiarHistorialAsync()
    {
        HistorialDesde = null;
        HistorialHasta = null;
        await ConsultarHistorialAsync();
    }

    [RelayCommand]
    private async Task HistorialAnteriorAsync()
    {
        if (!HayHistorialAnterior) return;
        _paginaHistorial--;
        await CargarHistorialAsync();
    }

    [RelayCommand]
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

    public async Task CargarHistorialAsync()
    {
        var socioActual = _socioActual();
        if (socioActual is null) return;
        var socio = socioActual.Value;
        var revision = ++_revisionConsulta;
        _consultaActual?.Cancel();
        using var consultaActual = CancellationTokenSource.CreateLinkedTokenSource(_tokenVida());
        _consultaActual = consultaActual;
        var token = consultaActual.Token;
        _cargandoHistorial = true;
        ErrorHistorial = null;
        NotificarHistorial();
        try
        {
            var consulta = new ConsultarActividadSocio(socio,
                HistorialDesde?.Date.ToUniversalTime(), HistorialHasta?.Date.AddDays(1).ToUniversalTime(),
                _paginaHistorial, _verTodoHistorial ? null : 8);
            var resultado = await _mediador.Send(consulta, token);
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
    }
}
