using System;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using SICAFIN.Desktop.Navigation;

namespace SICAFIN.Desktop.ViewModels;

/// <summary>
/// Base común de ViewModels de pantalla: centraliza IBusyState (Ocupado/IsBusy/BusyMessage)
/// para que cada pantalla no lo reimplemente por separado.
/// </summary>
public abstract partial class ViewModelBase : SICAFIN.Desktop.Navigation.ObservableViewModel, IBusyState
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBusy))]
    private bool _ocupado;

    public bool IsBusy => Ocupado;

    [ObservableProperty]
    private string _busyMessage = string.Empty;

    /// <summary>
    /// Ejecuta una operación de pantalla con estado ocupado: activa <see cref="Ocupado"/>,
    /// opcionalmente muestra <paramref name="mensaje"/>, traga la cancelación cooperativa
    /// (salvo <paramref name="tragarCancelacion"/> en false, que la deriva a
    /// <paramref name="alFallar"/> como antes) y deriva cualquier otro error a
    /// <paramref name="alFallar"/>, desactivando <see cref="Ocupado"/> siempre al final.
    /// Punto único del try/catch/finally que antes se copiaba en cada ViewModel.
    /// </summary>
    protected async Task EjecutarOperacionAsync(
        Func<Task> operacion,
        Action<Exception> alFallar,
        string? mensaje = null,
        bool tragarCancelacion = true)
    {
        ArgumentNullException.ThrowIfNull(operacion);
        ArgumentNullException.ThrowIfNull(alFallar);

        if (mensaje is not null)
        {
            BusyMessage = mensaje;
        }

        Ocupado = true;
        try
        {
            await operacion();
        }
        catch (OperationCanceledException) when (tragarCancelacion) { }
        catch (Exception ex)
        {
            alFallar(ex);
        }
        finally
        {
            Ocupado = false;
        }
    }
}
