using System;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.Presentation.Lifecycle;

/// <summary>Confirmación de un solo uso, vinculada a la sesión y vida originales.</summary>
internal static class ConfirmacionVigente
{
    public static IAsyncRelayCommand Crear(SesionActual sesion, Func<CancellationToken, Task> ejecutar,
        Func<bool> puedeEjecutar, CancellationToken vida)
    {
        var version = sesion.Version;
        var usada = false;
        return new AsyncRelayCommand(async ct =>
        {
            if (usada || vida.IsCancellationRequested || ct.IsCancellationRequested ||
                version != sesion.Version || !puedeEjecutar()) return;
            usada = true;
            using var ligada = CancellationTokenSource.CreateLinkedTokenSource(ct, vida);
            try { await ejecutar(ligada.Token); }
            catch (OperationCanceledException) { }
        });
    }
}
