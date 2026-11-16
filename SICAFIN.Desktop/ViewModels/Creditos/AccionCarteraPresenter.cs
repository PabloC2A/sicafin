using System.Threading.Tasks;
using System;
using System.Threading;
using MediatR;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Application.Creditos.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Validation;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Creditos;

/// <summary>La validación pertenece a la acción; el estado ocupado pertenece a la pantalla.</summary>
public abstract class AccionCarteraPresenter : ValidatedObject
{
    protected IMediator Mediador { get; }
    protected SesionActual Sesion { get; }
    protected NavigationStore Navigation { get; }
    protected IContextoAccionesCartera Contexto { get; }

    protected AccionCarteraPresenter(IMediator mediador, SesionActual sesion, NavigationStore navigationStore, IContextoAccionesCartera contexto)
    {
        Mediador = mediador;
        Sesion = sesion;
        Navigation = navigationStore;
        Contexto = contexto;
    }

    public CreditoDto? Credito => Contexto.Credito;
    public bool PuedeReestructurar => Credito?.PuedeReestructurarse == true;
    public bool TieneGarantes => Credito?.Garantes.Count > 0;
    public bool PuedeUsarCredito => Credito is not null && !Contexto.IsBusy && !Contexto.HayErrorCredito;

    public virtual void NotificarCreditoActualizado()
    {
        OnPropertyChanged(nameof(Credito));
        OnPropertyChanged(nameof(PuedeReestructurar));
        OnPropertyChanged(nameof(TieneGarantes));
        OnPropertyChanged(nameof(PuedeUsarCredito));
    }

    protected Task<T> EnviarAsync<T>(IRequest<T> solicitud, CancellationToken ct)
        => SolicitudVigente.EnviarAsync(Mediador, solicitud, Sesion, Contexto.CapturarVigencia(), Contexto.Vida, ct);

    protected IAsyncRelayCommand CrearConfirmacionVigente(Func<CancellationToken, Task> ejecutar)
    {
        var vigente = Contexto.CapturarVigencia();
        return ConfirmacionVigente.Crear(Sesion, ejecutar, () => vigente() && !Contexto.IsBusy, Contexto.Vida);
    }

    protected string UsuarioActual() => Sesion.UsuarioId;
    protected async Task<bool> RecargarCreditoAsync(Guid creditoId, CancellationToken ct)
    {
        try
        {
            var r = await EnviarAsync(new SICAFIN.Application.Creditos.Consultas.ObtenerCredito(creditoId), ct);
            ct.ThrowIfCancellationRequested();
            if (Credito?.Id != creditoId) return false;
            if (r.EsExitoso) { Contexto.ActualizarCredito(r.Valor); return true; }
            Contexto.MarcarErrorCredito("La operación se registró, pero no se pudo actualizar el crédito. Actualice antes de operar nuevamente.");
            Navigation.MostrarErrores(r.Errores);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            Contexto.MarcarErrorCredito("No se pudo actualizar el crédito. Actualice antes de operar nuevamente."); Navigation.MostrarErrorInesperado(ex);
        }
        return false;
    }
    protected Task EjecutarOperacionAsync(Func<Task> operacion, Action<Exception> alFallar, string? mensaje = null, bool tragarCancelacion = true)
        => Contexto.EjecutarAccionAsync(operacion, alFallar, mensaje, tragarCancelacion);
}
