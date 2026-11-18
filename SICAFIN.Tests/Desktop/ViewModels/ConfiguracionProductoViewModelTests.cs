using MediatR;
using NSubstitute;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Configuracion.Productos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class ConfiguracionProductoViewModelTests
{
    [Fact]
    public async Task FalloAlConsultarRangos_MuestraError_YNoSimulaCanastaVacia()
    {
        var m = Substitute.For<IMediator>();
        var canasta = new CanastaMoraDto(Guid.NewGuid(), "GENERAL", "Cartera General", null, 1);
        m.Send(Arg.Any<ObtenerCanastaProductoCredito>(), Arg.Any<CancellationToken>()).Returns(Resultado<CanastaMoraDto?>.Exitoso(canasta));
        m.Send(Arg.Any<ListarCanastasMora>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<CanastaMoraDto>>.Exitoso([canasta]));
        m.Send(Arg.Any<ListarRangosMora>(), Arg.Any<CancellationToken>()).Returns(
            Resultado<IReadOnlyList<RangoMoraDto>>.Fallido(DomainError.BusinessRule("No se pudieron consultar los rangos.")));
        using var nav = new NavigationStore();
        var vm = new ConfiguracionProductoViewModel(m, Sesion(), nav, Guid.NewGuid(), "Consumo Familiar", true, false, null,
            _ => Task.CompletedTask);
        await vm.CargaActual;
        Assert.True(vm.HayError);
        Assert.False(vm.Cargado);
        Assert.False(vm.SinRangos);
        Assert.False(vm.GuardarCommand.CanExecute(null));
        vm.Desactivar();
    }
    private static SesionActual Sesion(bool gestionar = true)
    {
        var sesion = new SesionActual();
        sesion.Iniciar(new SesionDto(Guid.NewGuid(), "admin", "Admin", Guid.NewGuid(), "Admin",
            gestionar ? [Permisos.CatalogosGestionar] : [], DateTime.UtcNow));
        return sesion;
    }

    [Fact]
    public async Task Retencion_EnviaGrupoElegidoEnUnaOperacion_YRecargaDespuesDelExito()
    {
        var mediator = Substitute.For<IMediator>();
        var group = new GrupoImpuestoDto(Guid.NewGuid(), "Grupo especial", null, true, []);
        mediator.Send(Arg.Any<ListarGruposImpuestos>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<GrupoImpuestoDto>>.Exitoso([group]));
        mediator.Send(Arg.Any<ActualizarRetencionProductoAhorro>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<Guid>.Exitoso(Guid.NewGuid()));
        using var nav = new NavigationStore();
        int reloads = 0;
        var id = Guid.NewGuid();
        var vm = new ConfiguracionProductoViewModel(mediator, Sesion(), nav, id, "Ahorro", false, false, null,
            _ => { reloads++; return Task.CompletedTask; });
        await vm.CargaActual;
        nav.ShowModal(vm);
        vm.RetieneImpuesto = true;
        vm.GrupoSeleccionado = vm.Grupos.Single(g => g.Id == group.Id);
        await vm.GuardarCommand.ExecuteAsync(null);
        await mediator.Received(1).Send(Arg.Is<ActualizarRetencionProductoAhorro>(c =>
            c.ProductoId == id && c.RetieneImpuesto && c.GrupoImpuestoId == group.Id && c.UsuarioId == "admin"), Arg.Any<CancellationToken>());
        await mediator.DidNotReceive().Send(Arg.Any<ActualizarProductoAhorro>(), Arg.Any<CancellationToken>());
        Assert.Equal(1, reloads);
        Assert.False(nav.IsModalOpen);
    }

    [Fact]
    public async Task RetencionRechazada_ConservaGrupoYDialogo_SinRecargar()
    {
        var mediator = Substitute.For<IMediator>();
        mediator.Send(Arg.Any<ListarGruposImpuestos>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<GrupoImpuestoDto>>.Exitoso([]));
        mediator.Send(Arg.Any<ActualizarRetencionProductoAhorro>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<Guid>.Fallido(DomainError.BusinessRule("El grupo no tiene tramos")));
        using var nav = new NavigationStore();
        int reloads = 0;
        var vm = new ConfiguracionProductoViewModel(mediator, Sesion(), nav, Guid.NewGuid(), "Ahorro", false, true, null,
            _ => { reloads++; return Task.CompletedTask; });
        await vm.CargaActual;
        nav.ShowModal(vm);
        var selection = vm.GrupoSeleccionado;
        await vm.GuardarCommand.ExecuteAsync(null);
        Assert.Same(selection, vm.GrupoSeleccionado);
        Assert.Contains("tramos", vm.ErrorConfiguracion);
        Assert.True(nav.IsModalOpen);
        Assert.Equal(0, reloads);
    }

    [Fact]
    public async Task CanastaExistente_SeConsultaYNoOfreceSobrescribirla()
    {
        var mediator = Substitute.For<IMediator>();
        var basket = new CanastaMoraDto(Guid.NewGuid(), "C01", "Canasta vigente", null, 1);
        mediator.Send(Arg.Any<ObtenerCanastaProductoCredito>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<CanastaMoraDto?>.Exitoso(basket));
        mediator.Send(Arg.Any<ListarCanastasMora>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<CanastaMoraDto>>.Exitoso([basket]));
        mediator.Send(Arg.Any<ListarRangosMora>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<RangoMoraDto>>.Exitoso([new(Guid.NewGuid(), "R1", "Atraso medio", 31, 60, 5m, basket.Id), new(Guid.NewGuid(), "R2", "Otra canasta", 1, 30, 1m, Guid.NewGuid())]));
        using var nav = new NavigationStore();
        var vm = new ConfiguracionProductoViewModel(mediator, Sesion(), nav, Guid.NewGuid(), "Crédito", true, false, null,
            _ => Task.CompletedTask);
        await vm.CargaActual;
        Assert.Equal(basket, vm.CanastaActual);
        Assert.False(vm.UseDrawer);
        Assert.False(vm.MostrarGuardar);
        Assert.Equal("Atraso medio", Assert.Single(vm.RangosCanasta).Nombre);
        Assert.Equal("31–60 días", Assert.Single(vm.RangosCanasta).Dias);
        Assert.False(vm.SinRangos);
        Assert.False(vm.GuardarCommand.CanExecute(null));
        await vm.GuardarCommand.ExecuteAsync(null);
        await mediator.DidNotReceive().Send(Arg.Any<MapearProductoCanasta>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CanastaGuardada_SiFallaLaRecarga_NoSeEnviaOtraAsignacion()
    {
        var mediator = Substitute.For<IMediator>();
        mediator.Send(Arg.Any<ListarRangosMora>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<RangoMoraDto>>.Exitoso([]));
        var basket = new CanastaMoraDto(Guid.NewGuid(), "C01", "Canasta", null, 1);
        mediator.Send(Arg.Any<ObtenerCanastaProductoCredito>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<CanastaMoraDto?>.Exitoso(null));
        mediator.Send(Arg.Any<ListarCanastasMora>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<CanastaMoraDto>>.Exitoso([basket]));
        mediator.Send(Arg.Any<MapearProductoCanasta>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<Guid>.Exitoso(Guid.NewGuid()));
        using var nav = new NavigationStore();
        var vm = new ConfiguracionProductoViewModel(mediator, Sesion(), nav, Guid.NewGuid(), "Crédito", true, false, null,
            _ => throw new InvalidOperationException("Recarga interrumpida"));
        await vm.CargaActual;
        vm.CanastaSeleccionada = vm.Canastas.Single();
        await vm.GuardarCommand.ExecuteAsync(null);
        await vm.GuardarCommand.ExecuteAsync(null);
        Assert.False(vm.GuardarCommand.CanExecute(null));
        Assert.Equal(basket, vm.CanastaActual);
        Assert.Contains("se guardó", vm.ErrorConfiguracion);
        await mediator.Received(1).Send(Arg.Is<MapearProductoCanasta>(c => c.CanastaId == basket.Id), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SinPermisoONoCarga_BloqueaElGuardado(bool tienePermiso)
    {
        var mediator = Substitute.For<IMediator>();
        mediator.Send(Arg.Any<ListarGruposImpuestos>(), Arg.Any<CancellationToken>())
            .Returns(tienePermiso
                ? Resultado<IReadOnlyList<GrupoImpuestoDto>>.Fallido(DomainError.Invalid("Catálogo no disponible"))
                : Resultado<IReadOnlyList<GrupoImpuestoDto>>.Exitoso([]));
        using var nav = new NavigationStore();
        var vm = new ConfiguracionProductoViewModel(mediator, Sesion(tienePermiso), nav, Guid.NewGuid(), "Ahorro", false, false, null,
            _ => Task.CompletedTask);
        await vm.CargaActual;
        await vm.GuardarCommand.ExecuteAsync(null);
        Assert.False(vm.GuardarCommand.CanExecute(null));
        await mediator.DidNotReceive().Send(Arg.Any<ActualizarRetencionProductoAhorro>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RetencionGuardada_SiFallaLaRecarga_ActualizarConservaElGrupoConfirmado()
    {
        var mediator = Substitute.For<IMediator>();
        var group = new GrupoImpuestoDto(Guid.NewGuid(), "Grupo confirmado", null, true, []);
        mediator.Send(Arg.Any<ListarGruposImpuestos>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<GrupoImpuestoDto>>.Exitoso([group]));
        mediator.Send(Arg.Any<ActualizarRetencionProductoAhorro>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<Guid>.Exitoso(Guid.NewGuid()));
        using var nav = new NavigationStore();
        var vm = new ConfiguracionProductoViewModel(mediator, Sesion(), nav, Guid.NewGuid(), "Ahorro", false, true, null,
            _ => throw new InvalidOperationException("Recarga interrumpida"));
        await vm.CargaActual;
        vm.GrupoSeleccionado = vm.Grupos.Single(g => g.Id == group.Id);
        await vm.GuardarCommand.ExecuteAsync(null);
        Assert.Contains("se guardó", vm.ErrorConfiguracion);
        await vm.CargarCommand.ExecuteAsync(null);
        Assert.Equal(group.Id, vm.GrupoSeleccionado!.Id);
        await mediator.Received(1).Send(Arg.Any<ActualizarRetencionProductoAhorro>(), Arg.Any<CancellationToken>());
    }
}
