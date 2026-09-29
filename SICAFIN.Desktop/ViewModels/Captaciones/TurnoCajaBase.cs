using CommunityToolkit.Mvvm.ComponentModel;
using MediatR;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Desktop.Navigation;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace SICAFIN.Desktop.ViewModels.Captaciones;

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
    protected Guid? TurnoIdParaEfectivo(bool esEfectivo) => esEfectivo ? TurnoActivo?.Id : null;

    protected async Task CargarTurnoAsync(IMediator mediador, CancellationToken ct)
    {
        var t = await mediador.Send(new ObtenerTurnoDelOperador(), ct);
        if (t.EsExitoso)
        {
            TurnoActivo = t.Valor;
        }
    }

    partial void OnTurnoActivoChanged(TurnoCajaDto? value) => OnPropertyChanged(nameof(TurnoTexto));
}
