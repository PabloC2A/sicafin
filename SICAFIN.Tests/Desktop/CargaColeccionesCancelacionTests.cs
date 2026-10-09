using System.Collections.ObjectModel;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.ViewModels;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Desktop;

public sealed class CargaColeccionesCancelacionTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Administracion_RespuestaOErrorPosteriorACancelar_NoPublicaEstado(bool falla)
    {
        var destino = new ObservableCollection<string> { "Vigente" };
        var respuesta = new TaskCompletionSource<Resultado<IReadOnlyList<string>>>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var navegacion = new NavigationStore();
        using var cancelacion = new CancellationTokenSource();
        string? error = null;
        var carga = CargaAdministracion.CargarAsync(destino, _ => respuesta.Task, navegacion, mensaje => error = mensaje, cancelacion.Token);
        cancelacion.Cancel();
        if (falla) respuesta.SetException(new InvalidOperationException("Error anterior"));
        else respuesta.SetResult(Resultado<IReadOnlyList<string>>.Exitoso(["Anterior"]));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => carga);
        Assert.Equal("Vigente", Assert.Single(destino));
        Assert.Null(error);
        Assert.False(navegacion.HayNotificacionAbierta);
    }

    [Fact]
    public async Task RespuestaPosteriorACancelar_NoReemplazaLaColeccion()
    {
        var destino = new ObservableCollection<string> { "Vigente" };
        var respuesta = new TaskCompletionSource<Resultado<IReadOnlyList<string>>>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var navegacion = new NavigationStore();
        using var cancelacion = new CancellationTokenSource();
        var carga = CargaColecciones.CargarAsync(destino, _ => respuesta.Task, navegacion, cancelacion.Token);
        cancelacion.Cancel();
        respuesta.SetResult(Resultado<IReadOnlyList<string>>.Exitoso(["Anterior"]));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => carga);
        Assert.Equal("Vigente", Assert.Single(destino));
        Assert.False(navegacion.HayNotificacionAbierta);
    }
}
