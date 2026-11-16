using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Application.Creditos.Dtos;

namespace SICAFIN.Desktop.ViewModels.Creditos;

/// <summary>Datos compartidos y operaciones del crédito que conserva la pantalla de cartera.</summary>
public interface IContextoAccionesCartera
{
    CancellationToken Vida { get; }
    Func<bool> CapturarVigencia();
    CreditoDto? Credito { get; }
    bool IsBusy { get; }
    bool HayErrorCredito { get; }
    void MarcarErrorCredito(string mensaje);
    TurnoCajaDto? TurnoActivo { get; }
    IReadOnlyList<MedioPagoDto> MediosPago { get; }
    Guid? SolicitudAvisoId { get; }
    void ActualizarCredito(CreditoDto credito);
    Task RecargarGestionAsync(CancellationToken ct);
    Task RecargarCarteraAsync(CancellationToken ct);
    Task EjecutarAccionAsync(Func<Task> operacion, Action<Exception> alFallar, string? mensaje, bool tragarCancelacion);
}
