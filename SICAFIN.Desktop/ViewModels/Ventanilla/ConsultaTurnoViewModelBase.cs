using System.ComponentModel;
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
    private const string MensajeError = "No se pudo actualizar el turno. Vuelve a consultar antes de operar.";
    private bool _consultaCargada;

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

    protected Task CargarTurnoActualAsync(IMediator mediador, NavigationStore navegacion, CancellationToken ct)
        => EjecutarOperacionAsync(async () =>
        {
            ErrorCarga = string.Empty;
            var resultado = await mediador.Send(new ObtenerTurnoDelOperador(), ct);
            if (!resultado.EsExitoso)
            {
                ErrorCarga = MensajeError;
                navegacion.MostrarErrores(resultado.Errores);
                return;
            }
            _consultaCargada = true;
            TurnoAbierto = resultado.Valor;
            OnPropertyChanged(nameof(MostrarSinTurno));
        }, ex =>
        {
            ErrorCarga = MensajeError;
            navegacion.MostrarErrorInesperado(ex);
        }, mensaje: "Consultando el turno y su saldo...");
}
