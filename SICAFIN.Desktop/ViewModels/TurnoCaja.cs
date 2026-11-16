using MediatR;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace SICAFIN.Desktop.ViewModels;

/// <summary>
/// Carga de turno y formas de pago en un solo lugar (lógica compartida por
/// las bases TurnoCajaBase/MediosPagoBase y por pantallas que no pueden
/// heredarlas, como Cartera). Cambiar la consulta aquí aplica a todas.
/// </summary>
public static class TurnoCaja
{
    public static Task<TurnoCajaDto?> CargarTurnoAsync(IMediator mediador, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(mediador);
        return CargarTurnoAsync(token => mediador.Send(new ObtenerTurnoDelOperador(), token), ct);
    }

    public static async Task<TurnoCajaDto?> CargarTurnoAsync(
        Func<CancellationToken, Task<SICAFIN.Domain.Common.Resultado<TurnoCajaDto?>>> consulta, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(consulta);
        var t = await consulta(ct);
        ct.ThrowIfCancellationRequested();
        return t.EsExitoso ? t.Valor : null;
    }

    public static Task<bool> CargarMediosAsync(
        IMediator mediador,
        ObservableCollection<MedioPagoDto> destino,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(mediador);
        return CargarMediosAsync(token => mediador.Send(new ListarMediosPago(SoloActivos: true), token), destino, ct);
    }

    public static async Task<bool> CargarMediosAsync(
        Func<CancellationToken, Task<SICAFIN.Domain.Common.Resultado<IReadOnlyList<MedioPagoDto>>>> consulta,
        ObservableCollection<MedioPagoDto> destino, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(consulta);
        ArgumentNullException.ThrowIfNull(destino);
        var m = await consulta(ct);
        ct.ThrowIfCancellationRequested();
        if (!m.EsExitoso)
        {
            return false;
        }

        destino.Clear();
        foreach (var medio in m.Valor)
        {
            destino.Add(medio);
        }

        return true;
    }

    public static Guid IdEfectivoPorDefecto(IEnumerable<MedioPagoDto> medios)
    {
        ArgumentNullException.ThrowIfNull(medios);

        return medios.FirstOrDefault(x => x.EsEfectivo)?.Id
            ?? medios.FirstOrDefault()?.Id ?? Guid.Empty;
    }

    public static Guid? TurnoIdParaEfectivo(TurnoCajaDto? turno, bool esEfectivo) =>
        esEfectivo ? turno?.Id : null;
}
