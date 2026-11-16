using System;
using System.Threading;
using System.Threading.Tasks;
using MediatR;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.Presentation.Lifecycle;

/// <summary>Enlaza una solicitud a la vida de pantalla y descarta resultados y errores de otro contexto.
/// No autoriza la operación ni revierte cambios persistidos por el backend.</summary>
internal static class SolicitudVigente
{
    public static async Task<T> EnviarAsync<T>(IMediator mediador, IRequest<T> solicitud,
        SesionActual sesion, Func<bool> mismoContexto, CancellationToken vida, CancellationToken ct)
    {
        var version = sesion.Version;
        using var ligada = CancellationTokenSource.CreateLinkedTokenSource(ct, vida);
        bool Vigente() => !ligada.IsCancellationRequested && version == sesion.Version && mismoContexto();
        if (!Vigente()) throw new OperationCanceledException(ligada.Token);
        T resultado;
        try { resultado = await mediador.Send(solicitud, ligada.Token); }
        catch (Exception) when (!Vigente()) { throw new OperationCanceledException(ligada.Token); }
        if (!Vigente()) throw new OperationCanceledException(ligada.Token);
        return resultado;
    }
}
