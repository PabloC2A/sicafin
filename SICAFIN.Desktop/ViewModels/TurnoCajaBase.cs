using System.Threading.Tasks;
using System.Threading;
using System;
using CommunityToolkit.Mvvm.ComponentModel;
using MediatR;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.Presentation.Messages;

namespace SICAFIN.Desktop.ViewModels;

/// <summary>
/// Pantallas que operan con turno de caja en un solo lugar.
/// Cambiar el texto o la carga del turno aquí aplica a todas.
/// </summary>
public abstract partial class TurnoCajaBase : ViewModelBase
{
    [ObservableProperty]
    private TurnoCajaDto? _turnoActivo;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TurnoTexto))]
    private bool _errorConsultaTurno;

    public string TurnoTexto => ErrorConsultaTurno
        ? "No se pudo consultar el turno. Actualice antes de operar en efectivo."
        : TurnoActivo is null
        ? TextoSinTurno
        : TextosComunes.TurnoAbierto;

    /// <summary>Texto cuando no hay turno; cada pantalla puede precisarlo.</summary>
    protected virtual string TextoSinTurno => "Sin turno abierto asignado a su usuario (solo pagos sin efectivo).";

    /// <summary>Id del turno para operaciones en efectivo; null si no aplica.</summary>
    protected Guid? TurnoIdParaEfectivo(bool esEfectivo) => TurnoCaja.TurnoIdParaEfectivo(TurnoActivo, esEfectivo);

    protected Task CargarTurnoAsync(IMediator mediador, CancellationToken ct) =>
        CargarTurnoAsync(token => mediador.Send(new ObtenerTurnoDelOperador(), token), ct);

    protected async Task CargarTurnoAsync(Func<CancellationToken, Task<SICAFIN.Domain.Common.Resultado<TurnoCajaDto?>>> consulta, CancellationToken ct)
    {
        TurnoActivo = null;
        ErrorConsultaTurno = false;
        SICAFIN.Domain.Common.Resultado<TurnoCajaDto?> resultado;
        try
        {
            resultado = await consulta(ct);
            ct.ThrowIfCancellationRequested();
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            ErrorConsultaTurno = true;
            throw;
        }
        if (!resultado.EsExitoso)
        {
            ErrorConsultaTurno = true;
            return;
        }
        TurnoActivo = resultado.Valor;
    }

    partial void OnTurnoActivoChanged(TurnoCajaDto? value) => OnPropertyChanged(nameof(TurnoTexto));
}
