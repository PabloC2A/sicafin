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
    [Fact]
    public async Task PaginadorCompartido_NavegaPorNumeroYConservaRangos()
    {
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<ConsultarActividadSocio>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            var consulta = call.Arg<ConsultarActividadSocio>();
            var cantidad = consulta.TamanoPagina is null ? 17 : consulta.Pagina == 3 ? 1 : 8;
            var registro = new ActividadSocioRegistro(new DateTime(2026, 10, 7), "EditarSocio", "operador", "Completado", "Actual");
            return Resultado<ActividadSocioPagina>.Exitoso(new(Enumerable.Repeat(registro, cantidad).ToArray(), 17));
        });
        using var nav = new NavigationStore();
        var socio = Guid.NewGuid();
        var historial = new HistorialSocioPresenter(mediador, nav, () => socio, () => CancellationToken.None);
        await historial.CargarHistorialAsync();
        SICAFIN.Desktop.Presentation.Pagination.IPaginable paginador = historial;
        Assert.Equal(3, paginador.TotalPages);
        Assert.Equal(1, paginador.ShowingFrom);
        Assert.Equal(8, paginador.ShowingTo);
        Assert.False(paginador.PreviousPageCommand.CanExecute(null));
        Assert.False(paginador.GoToPageCommand.CanExecute(4));
        await historial.IrAPaginaCommand.ExecuteAsync(3);
        Assert.Equal(3, paginador.CurrentPage);
        Assert.Equal(17, paginador.ShowingFrom);
        Assert.Equal(17, paginador.ShowingTo);
        Assert.False(paginador.NextPageCommand.CanExecute(null));
        Assert.Equal(3, paginador.PageNumbers.Count());
        await historial.TodoHistorialCommand.ExecuteAsync(null);
        Assert.False(historial.MostrarPaginacionHistorial);
        Assert.Equal(17, historial.ActividadSocio.Count);
    }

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
