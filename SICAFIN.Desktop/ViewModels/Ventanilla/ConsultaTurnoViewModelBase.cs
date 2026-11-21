using System;
using System.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using MediatR;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;

namespace SICAFIN.Desktop.ViewModels.Ventanilla;

/// <summary>
/// Consulta de turno para el tablero y el arqueo. Distingue ausencia de turno
/// de una consulta fallida y conserva el último turno cuando falla la recarga.
/// </summary>
public abstract partial class ConsultaTurnoViewModelBase : ViewModelBase
{
    protected const string MensajeErrorConsultaTurno = "No se pudo actualizar el turno. Vuelve a consultar antes de operar.";
    private bool _consultaCargada;
    private long _revisionConsulta;
    protected IMediator Mediador { get; }
    protected SesionActual Sesion { get; }
    protected NavigationStore Navegacion { get; }

    protected ConsultaTurnoViewModelBase(IMediator mediador, SesionActual sesion, NavigationStore navigationStore)
    {
        Mediador = mediador; Sesion = sesion; Navegacion = navigationStore;
    }

    protected Func<bool> CapturarContexto()
    {
        var vida = TokenVida; var version = Sesion.Version; var revision = _revisionConsulta; var turno = TurnoAbierto;
        return () => !vida.IsCancellationRequested && version == Sesion.Version && revision == _revisionConsulta && ReferenceEquals(turno, TurnoAbierto);
    }

    protected Task<T> EnviarAsync<T>(IRequest<T> solicitud, CancellationToken ct)
        => SolicitudVigente.EnviarAsync(Mediador, solicitud, Sesion, CapturarContexto(), TokenVida, ct);

    protected IAsyncRelayCommand CrearConfirmacionVigente(Func<CancellationToken, Task> ejecutar)
    {
        var vigente = CapturarContexto();
        return ConfirmacionVigente.Crear(Sesion, ejecutar, () => vigente() && PuedeEditar, TokenVida);
    }

    protected bool TienePermisoOperacion => Sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.AhorrosOperar);


    [ObservableProperty] private string _errorCarga = string.Empty;
    [ObservableProperty] private TurnoCajaDto? _turnoAbierto;

    public bool HayTurnoAbierto => TurnoAbierto is not null;
    public bool MostrarSinTurno => _consultaCargada && !IsBusy && !HayTurnoAbierto && string.IsNullOrWhiteSpace(ErrorCarga);
    public bool HayErrorCarga => !string.IsNullOrWhiteSpace(ErrorCarga);
    public bool PuedeEditar => !IsBusy && !HayErrorCarga;

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName is nameof(IsBusy) or nameof(ErrorCarga) or nameof(TurnoAbierto))
        {
            OnPropertyChanged(nameof(MostrarSinTurno));
            OnPropertyChanged(nameof(HayErrorCarga));
            OnPropertyChanged(nameof(PuedeEditar));
        }
    }

    partial void OnTurnoAbiertoChanged(TurnoCajaDto? value)
    {
        OnPropertyChanged(nameof(HayTurnoAbierto));
        AlCambiarTurno(value);
    }

    protected abstract void AlCambiarTurno(TurnoCajaDto? value);

    protected Task CargarTurnoActualAsync(CancellationToken ct)
    {
        _revisionConsulta++;
        return EjecutarOperacionAsync(async () =>
        {
            ErrorCarga = string.Empty;
            var resultado = await EnviarAsync(new ObtenerTurnoDelOperador(), ct);
            if (!resultado.EsExitoso)
            {
                ErrorCarga = MensajeErrorConsultaTurno;
                Navegacion.MostrarErrores(resultado.Errores);
                return;
            }
            _consultaCargada = true;
            TurnoAbierto = resultado.Valor;
            OnPropertyChanged(nameof(MostrarSinTurno));
        }, ex =>
        {
            ErrorCarga = MensajeErrorConsultaTurno;
            Navegacion.MostrarErrorInesperado(ex);
        }, mensaje: "Consultando el turno y su saldo...");
    }
}
