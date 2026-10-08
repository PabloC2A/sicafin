using System.Threading.Tasks;
using System;
using MediatR;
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

    public virtual void NotificarCreditoActualizado()
    {
        OnPropertyChanged(nameof(Credito));
        OnPropertyChanged(nameof(PuedeReestructurar));
        OnPropertyChanged(nameof(TieneGarantes));
    }

    protected string UsuarioActual() => Sesion.UsuarioId;
    protected Task EjecutarOperacionAsync(Func<Task> operacion, Action<Exception> alFallar, string? mensaje = null, bool tragarCancelacion = true)
        => Contexto.EjecutarAccionAsync(operacion, alFallar, mensaje, tragarCancelacion);
}
