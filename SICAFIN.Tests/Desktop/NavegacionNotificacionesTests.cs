using MediatR;
using NSubstitute;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Application.Creditos.Dtos;
using SICAFIN.Application.Creditos.Handlers;
using SICAFIN.Application.Notificaciones;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Creditos;
using SICAFIN.Desktop.ViewModels.Ventanilla;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Tests.Desktop;

public sealed class NavegacionNotificacionesTests
{
    private static NotificacionDto Aviso(string tipo, Guid? referencia) => new(Guid.NewGuid(), tipo,
        "Texto sin número de crédito: el destino debe depender de la referencia.", new DateOnly(2026, 10, 4), referencia);
    internal static CreditoDto Credito(Guid id, string estado = "Activo") => new(id, "CRE-01-000123", Guid.NewGuid(),
        Guid.NewGuid(), 1000m, 1000m, 18m, 12, estado, new DateOnly(2026, 10, 1), null, null, 1000m, [], [], [], []);

    [Theory]
    [InlineData(null)]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public async Task SinReferencia_NoConsultaNiNavega(string? id)
    {
        var mediator = Substitute.For<IMediator>();
        var resolver = new ResolvedorDestinoNotificacion(mediator, _ => true);
        var result = await resolver.ResolverAsync(Aviso("CuotaVencida", id is null ? null : Guid.Parse(id)), default);
        Assert.False(result.EsExitoso);
        Assert.Empty(mediator.ReceivedCalls());
    }

    [Fact]
    public async Task Provision_SinPermiso_NoConsultaElCredito()
    {
        var mediator=Substitute.For<IMediator>();
        var result=await new ResolvedorDestinoNotificacion(mediator,_=>false).ResolverAsync(Aviso("ProvisionGenerada",Guid.NewGuid()),default);
        Assert.False(result.EsExitoso);Assert.Equal("FORBIDDEN",result.Errores[0].Codigo);Assert.Empty(mediator.ReceivedCalls());
    }

    [Fact]
    public async Task Provision_DeOtraAgencia_NoNavega()
    {
        var mediator=Substitute.For<IMediator>();var id=Guid.NewGuid();
        mediator.Send(new ObtenerCredito(id),Arg.Any<CancellationToken>()).Returns(Resultado<CreditoDto>.Exitoso(Credito(id) with {SucursalId=Guid.NewGuid()}));
        var aviso=Aviso("ProvisionGenerada",id) with {SucursalId=Guid.NewGuid()};
        var result=await new ResolvedorDestinoNotificacion(mediator,_=>true).ResolverAsync(aviso,default);
        Assert.False(result.EsExitoso);
    }

    [Fact]
    public async Task SinPermiso_NoConsultaElCredito()
    {
        var mediator = Substitute.For<IMediator>();
        var result = await new ResolvedorDestinoNotificacion(mediator, _ => false)
            .ResolverAsync(Aviso("CreditoPorAprobar", Guid.NewGuid()), default);
        Assert.Equal("FORBIDDEN", result.Errores[0].Codigo);
        Assert.Empty(mediator.ReceivedCalls());
    }

    [Theory]
    [InlineData("CuotaVencida", "Activo", true, Rutas.Prestamos)]
    [InlineData("ProvisionGenerada", "Activo", false, Rutas.CarteraCredito)]
    [InlineData("CreditoPorAprobar", "Solicitado", true, Rutas.AprobacionCredito)]
    [InlineData("CreditoPorAprobar", "Solicitado", false, Rutas.Prestamos)]
    [InlineData("CreditoPorAprobar", "Activo", true, Rutas.Prestamos)]
    public async Task Credito_RespetaReferenciaEstadoYPermiso(string tipo, string estado, bool aprobar, string ruta)
    {
        var mediator = Substitute.For<IMediator>();
        var id = Guid.NewGuid();
        mediator.Send(new ObtenerCredito(id), Arg.Any<CancellationToken>()).Returns(Resultado<CreditoDto>.Exitoso(Credito(id, estado)));
        var resolver = new ResolvedorDestinoNotificacion(mediator, permiso => permiso != Permisos.CreditosAprobar || aprobar);
        var result = await resolver.ResolverAsync(Aviso(tipo, id), default);
        Assert.True(result.EsExitoso);
        Assert.Equal(ruta, result.Valor.Ruta);
        Assert.Equal(id, Assert.IsType<CreditoParams>(result.Valor.Parametro).CreditoId);
    }

    [Fact]
    public async Task Reestructura_ResuelveSolicitudSinInterpretarMensaje()
    {
        var mediator = Substitute.For<IMediator>();
        var sol = Guid.NewGuid(); var credito = Guid.NewGuid();
        mediator.Send(new ObtenerCredito(sol), Arg.Any<CancellationToken>()).Returns(Resultado<CreditoDto>.Fallido(DomainError.NotFound("Crédito", sol)));
        mediator.Send(new ObtenerCreditoDeSolicitud(sol), Arg.Any<CancellationToken>()).Returns(Resultado<Guid>.Exitoso(credito));
        mediator.Send(new ObtenerCredito(credito), Arg.Any<CancellationToken>()).Returns(Resultado<CreditoDto>.Exitoso(Credito(credito)));
        var result = await new ResolvedorDestinoNotificacion(mediator, _ => true).ResolverAsync(Aviso("CreditoPorAprobar", sol), default);
        Assert.Equal(Rutas.Restructuracion, result.Valor.Ruta);
        Assert.Equal(new CreditoParams(credito, sol), result.Valor.Parametro);
    }

    [Fact]
    public async Task CuotaConCreditoEliminado_NoDevuelveDestino()
    {
        var mediator = Substitute.For<IMediator>(); var id = Guid.NewGuid();
        mediator.Send(new ObtenerCredito(id), Arg.Any<CancellationToken>()).Returns(Resultado<CreditoDto>.Fallido(DomainError.NotFound("Crédito", id)));
        var result = await new ResolvedorDestinoNotificacion(mediator, _ => true).ResolverAsync(Aviso("CuotaVencida", id), default);
        Assert.False(result.EsExitoso);
    }

    [Fact]
    public async Task TurnoAbreRegistroExactoEnSuPagina()
    {
        var mediator = Substitute.For<IMediator>();
        var turnos = Enumerable.Range(0, 12).Select(i => new TurnoCajaDto(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            new DateTime(2026, 10, 4).AddDays(-i), "Operador", 0, 0, "Abierto", null, null, null, null, [])).ToArray();
        mediator.Send(Arg.Any<ListarTurnos>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<TurnoCajaDto>>.Exitoso(turnos));
        mediator.Send(Arg.Any<ListarCajas>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<CajaDto>>.Exitoso([]));
        var result = await new ResolvedorDestinoNotificacion(mediator, _ => true).ResolverAsync(Aviso("TurnoSinCerrar", turnos[10].Id), default);
        Assert.Equal(Rutas.HistorialTurnos, result.Valor.Ruta);

        var cargaPendiente = new TaskCompletionSource<Resultado<IReadOnlyList<TurnoCajaDto>>>(TaskCreationOptions.RunContinuationsAsynchronously);
        mediator.Send(Arg.Any<ListarTurnos>(), Arg.Any<CancellationToken>()).Returns(cargaPendiente.Task);
        using var nav = new NavigationStore();
        var vm = new CajaHistorialViewModel(mediator, new SesionActual(), nav);
        vm.SeleccionarDesdeAviso(Assert.IsType<TurnoCajaParams>(result.Valor.Parametro).TurnoId);
        Assert.Null(vm.TurnoSeleccionado);

        cargaPendiente.SetResult(Resultado<IReadOnlyList<TurnoCajaDto>>.Exitoso(turnos));
        await vm.CargaActual;
        Assert.Equal(turnos[10].Id, vm.TurnoSeleccionado?.Id);
        Assert.Equal(2, vm.CurrentPage);
        Assert.Contains(vm.DisplayedItems, t => t.Id == turnos[10].Id);

        vm.SearchText = "sin coincidencia";
        await vm.FiltrarCommand.ExecuteAsync(null);
        Assert.Null(vm.TurnoSeleccionado);
        Assert.Empty(vm.DisplayedItems);

        vm.SearchText = string.Empty;
        await vm.RecargarCommand.ExecuteAsync(null);
        Assert.Null(vm.TurnoSeleccionado);
        Assert.Equal(1, vm.CurrentPage);
    }

    [Fact]
    public async Task ConsultaDeSolicitud_DevuelveCreditoYNuncaModifica()
    {
        var repo = Substitute.For<ISolicitudReestructuraRepositorio>();
        var sol = SolicitudReestructura.Solicitar(Guid.NewGuid(), TipoReestructura.ExtensionPlazo, 2, 0, null,
            "Solicitud de prueba", "oficial", new DateOnly(2026, 10, 4));
        repo.ObtenerPorIdAsync(sol.Id, Arg.Any<CancellationToken>()).Returns(sol);
        var handler = new ObtenerCreditoDeSolicitudHandler(repo);
        Assert.Equal(sol.CreditoId, (await handler.Handle(new ObtenerCreditoDeSolicitud(sol.Id), default)).Valor);
        Assert.Equal("INVALID", (await handler.Handle(new ObtenerCreditoDeSolicitud(Guid.Empty), default)).Errores[0].Codigo);
        Assert.Equal("NOT_FOUND", (await handler.Handle(new ObtenerCreditoDeSolicitud(Guid.NewGuid()), default)).Errores[0].Codigo);
        repo.DidNotReceiveWithAnyArgs().Actualizar(default!);
    }
}
