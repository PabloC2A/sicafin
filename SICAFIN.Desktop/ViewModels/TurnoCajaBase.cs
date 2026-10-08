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

    public string TurnoTexto => TurnoActivo is null
        ? TextoSinTurno
        : TextosComunes.TurnoAbierto;

    /// <summary>Texto cuando no hay turno; cada pantalla puede precisarlo.</summary>
    protected virtual string TextoSinTurno => "Sin turno abierto (solo pagos sin efectivo)";

    /// <summary>Id del turno para operaciones en efectivo; null si no aplica.</summary>
    protected Guid? TurnoIdParaEfectivo(bool esEfectivo) => TurnoCaja.TurnoIdParaEfectivo(TurnoActivo, esEfectivo);

    protected async Task CargarTurnoAsync(IMediator mediador, CancellationToken ct)
    {
        var turno = await TurnoCaja.CargarTurnoAsync(mediador, ct);
        if (turno is not null)
        {
            TurnoActivo = turno;
        }
    }

    partial void OnTurnoActivoChanged(TurnoCajaDto? value) => OnPropertyChanged(nameof(TurnoTexto));
}
