using MediatR;
using NSubstitute;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.ViewModels.Socios;
using SICAFIN.Domain.Auditoria;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class HistorialSocioPresenterTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CambiarSocio_PermiteNuevaCargaYDescartaResultadoOErrorAnterior(bool fallaAnterior)
    {
        var mediador = Substitute.For<IMediator>();
        var anterior = new TaskCompletionSource<Resultado<ActividadSocioPagina>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var nueva = new TaskCompletionSource<Resultado<ActividadSocioPagina>>(TaskCreationOptions.RunContinuationsAsynchronously);
        mediador.Send(Arg.Any<ConsultarActividadSocio>(), Arg.Any<CancellationToken>()).Returns(anterior.Task, nueva.Task);
        var socioInicial = Guid.NewGuid();
        var socio = socioInicial;
        using var navegacion = new NavigationStore();
        var historial = new HistorialSocioPresenter(mediador, navegacion, () => socio, () => CancellationToken.None);
        var primera = historial.CargarHistorialAsync();
        socio = Guid.NewGuid();
        historial.ReiniciarParaSocio();
        socio = socioInicial;
        historial.ReiniciarParaSocio();
        var segunda = historial.CargarHistorialAsync();
        Assert.Equal(2, mediador.ReceivedCalls().Count());
        if (fallaAnterior) anterior.SetException(new InvalidOperationException("Respuesta anterior"));
        else anterior.SetResult(Resultado<ActividadSocioPagina>.Exitoso(new([], 0)));
        await primera;
        Assert.False(historial.PuedeConsultarHistorial);
        Assert.Null(historial.ErrorHistorial);
        nueva.SetResult(Resultado<ActividadSocioPagina>.Exitoso(new(
            [new ActividadSocioRegistro(new DateTime(2026, 10, 7), "EditarSocio", "operador", "Completado", "Actual")], 1)));
        await segunda;
        Assert.Equal("Actual", Assert.Single(historial.ActividadSocio).Detalle);
        Assert.True(historial.PuedeConsultarHistorial);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RespuestaTardia_TrasCambioDeSocioOCancelacion_SeDescarta(bool cancelar)
    {
        var mediador = Substitute.For<IMediator>();
        var pendiente = new TaskCompletionSource<Resultado<ActividadSocioPagina>>(TaskCreationOptions.RunContinuationsAsynchronously);
        mediador.Send(Arg.Any<ConsultarActividadSocio>(), Arg.Any<CancellationToken>()).Returns(pendiente.Task);
        var socio = Guid.NewGuid();
        using var vida = new CancellationTokenSource();
        using var navegacion = new NavigationStore();
        var historial = new HistorialSocioPresenter(mediador, navegacion, () => socio, () => vida.Token);
        var carga = historial.CargarHistorialAsync();
        Assert.False(historial.PuedeConsultarHistorial);
        if (cancelar) vida.Cancel();
        else socio = Guid.NewGuid();
        pendiente.SetResult(Resultado<ActividadSocioPagina>.Exitoso(new(
            [new ActividadSocioRegistro(new DateTime(2026, 10, 7), "EditarSocio", "operador", "Completado", "Anterior")], 1)));
        await carga;
        Assert.Empty(historial.ActividadSocio);
        Assert.Null(historial.ErrorHistorial);
        Assert.True(historial.PuedeConsultarHistorial);
    }
}
