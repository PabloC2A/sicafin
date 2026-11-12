using MediatR;
using NSubstitute;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Application.Productos.Consultas;
using SICAFIN.Application.Productos.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Configuracion.Productos;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class EditoresProductoTests
{
    private static ProductosViewModel Catalogo(IMediator mediador, NavigationStore navigation)
    {
        mediador.Send(Arg.Any<ListarProductosCredito>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<ProductoCreditoDto>>.Exitoso([]));
        mediador.Send(Arg.Any<ListarProductosAhorro>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<ProductoAhorroDto>>.Exitoso([]));
        mediador.Send(Arg.Any<ListarProductosAporte>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<ProductoAporteDto>>.Exitoso([]));
        mediador.Send(Arg.Any<ListarProductosPendientesDeHabilitar>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<ProductoPendienteDto>>.Exitoso([]));
        return new(mediador, new SesionActual(), navigation, new DialogService(mediador, navigation));
    }

    [Fact]
    public async Task ValidacionCredito_NoContaminaLosOtrosEditores_YSeLimpiaAlReabrir()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigation = new NavigationStore();
        var catalogo = Catalogo(mediador, navigation);
        catalogo.NuevoProductoCreditoCommand.Execute(null);
        await catalogo.EditorCredito.GuardarProductoCreditoCommand.ExecuteAsync(null);

        Assert.True(catalogo.EditorCredito.HasErrors);
        Assert.False(catalogo.EditorCredito.GuardarProductoCreditoCommand.CanExecute(null));
        Assert.False(catalogo.EditorAhorro.HasErrors);
        Assert.False(catalogo.EditorAporte.HasErrors);
        Assert.False(catalogo.HasErrors);
        catalogo.EditorCredito.NuevoCreditoNombre = "Microcrédito";
        Assert.False(catalogo.EditorCredito.HasErrors);
        catalogo.EditorCredito.NuevoCreditoMontoMaximo = 1;
        await catalogo.EditorCredito.GuardarProductoCreditoCommand.ExecuteAsync(null);
        Assert.True(catalogo.EditorCredito.HasErrors);
        catalogo.NuevoProductoCreditoCommand.Execute(null);
        Assert.False(catalogo.EditorCredito.HasErrors);
        Assert.True(catalogo.EditorCredito.GuardarProductoCreditoCommand.CanExecute(null));
    }

    [Fact]
    public async Task CrearAhorro_NormalizaCampos_CierraDialogo_YRecargaSoloAhorros()
    {
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<CrearProductoAhorro>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<Guid>.Exitoso(Guid.NewGuid()));
        using var navigation = new NavigationStore();
        var catalogo = Catalogo(mediador, navigation);
        await catalogo.CargaActual;
        mediador.ClearReceivedCalls();
        catalogo.NuevoProductoAhorroCommand.Execute(null);
        catalogo.EditorAhorro.NuevoAhorroNombre = "  Escolar  ";
        catalogo.EditorAhorro.NuevoAhorroDescripcion = "  Ahorro programado  ";
        catalogo.EditorAhorro.NuevoAhorroSaldoMinimo = null;

        await catalogo.EditorAhorro.GuardarProductoAhorroCommand.ExecuteAsync(null);

        await mediador.Received(1).Send(Arg.Is<CrearProductoAhorro>(c =>
            c.Nombre == "Escolar" && c.Descripcion == "Ahorro programado" && c.SaldoMinimoApertura == 0), Arg.Any<CancellationToken>());
        await mediador.Received(1).Send(Arg.Any<ListarProductosAhorro>(), Arg.Any<CancellationToken>());
        await mediador.Received(1).Send(Arg.Any<ListarProductosPendientesDeHabilitar>(), Arg.Any<CancellationToken>());
        await mediador.DidNotReceive().Send(Arg.Any<ListarProductosCredito>(), Arg.Any<CancellationToken>());
        await mediador.DidNotReceive().Send(Arg.Any<ListarProductosAporte>(), Arg.Any<CancellationToken>());
        Assert.False(navigation.IsModalOpen);
    }

    [Fact]
    public async Task EditarAporte_ActualizaValor_SinCrearOtroProducto()
    {
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<ActualizarValorAporte>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<Guid>.Exitoso(Guid.NewGuid()));
        using var navigation = new NavigationStore();
        var catalogo = Catalogo(mediador, navigation);
        var producto = new ProductoAporteDto(Guid.NewGuid(), "Certificado", null, 10, 1, true);
        catalogo.EditarValorAporteCommand.Execute(producto);
        catalogo.EditorAporte.NuevoAporteValorNominal = 25;

        await catalogo.EditorAporte.GuardarProductoAporteCommand.ExecuteAsync(null);

        await mediador.Received(1).Send(Arg.Is<ActualizarValorAporte>(c => c.ProductoId == producto.Id && c.NuevoValor == 25), Arg.Any<CancellationToken>());
        await mediador.DidNotReceive().Send(Arg.Any<CrearProductoAporte>(), Arg.Any<CancellationToken>());
        Assert.False(navigation.IsModalOpen);
    }

    [Fact]
    public async Task GuardadoFallido_ConservaDialogoYDatos_SinRecargarCatalogo()
    {
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<CrearProductoAhorro>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<Guid>.Fallido(new DomainError("PRODUCTO_DUPLICADO", "El nombre ya existe.")));
        using var navigation = new NavigationStore();
        var catalogo = Catalogo(mediador, navigation);
        await catalogo.CargaActual;
        mediador.ClearReceivedCalls();
        catalogo.NuevoProductoAhorroCommand.Execute(null);
        var dialogo = navigation.CurrentModalViewModel;
        catalogo.EditorAhorro.NuevoAhorroNombre = "Vista";

        await catalogo.EditorAhorro.GuardarProductoAhorroCommand.ExecuteAsync(null);

        Assert.Same(dialogo, navigation.CurrentModalViewModel);
        Assert.Equal("Vista", catalogo.EditorAhorro.NuevoAhorroNombre);
        Assert.False(catalogo.IsBusy);
        await mediador.DidNotReceive().Send(Arg.Any<ListarProductosAhorro>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task EditarCredito_ConservaIdentidad_YEnviaParametrosFinancieros()
    {
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<ActualizarProductoCredito>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<Guid>.Exitoso(Guid.NewGuid()));
        using var navigation = new NavigationStore();
        var catalogo = Catalogo(mediador, navigation);
        var producto = new ProductoCreditoDto(Guid.NewGuid(), "Microcrédito", "Detalle", 15, 3, 500, 20000, 36, true, true, 365);
        catalogo.EditarProductoCreditoCommand.Execute(producto);
        catalogo.EditorCredito.NuevoCreditoTasaInteres = 12;
        catalogo.EditorCredito.NuevoCreditoBaseMoraDias = 360;

        await catalogo.EditorCredito.GuardarProductoCreditoCommand.ExecuteAsync(null);

        await mediador.Received(1).Send(Arg.Is<ActualizarProductoCredito>(c =>
            c.ProductoId == producto.Id && c.TasaInteresAnual == 12 && c.TasaMoraAnual == 3
            && c.MontoMinimo == 500 && c.MontoMaximo == 20000 && c.PlazoMaximoMeses == 36 && c.BaseMoraAnualDias == 360), Arg.Any<CancellationToken>());
        await mediador.DidNotReceive().Send(Arg.Any<CrearProductoCredito>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task EditarAhorro_ActualizaSoloLaTasa_YNuevoRestableceModoYValores()
    {
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<ActualizarTasaAhorro>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<Guid>.Exitoso(Guid.NewGuid()));
        using var navigation = new NavigationStore();
        var catalogo = Catalogo(mediador, navigation);
        var producto = new ProductoAhorroDto(Guid.NewGuid(), "Plazo fijo", "Detalle", "PlazoFijo", 7, 100, 12, true);
        catalogo.EditarTasaAhorroCommand.Execute(producto);
        catalogo.EditorAhorro.NuevoAhorroTasaInteres = 8;

        await catalogo.EditorAhorro.GuardarProductoAhorroCommand.ExecuteAsync(null);

        await mediador.Received(1).Send(Arg.Is<ActualizarTasaAhorro>(c => c.ProductoId == producto.Id && c.NuevaTasa == 8), Arg.Any<CancellationToken>());
        await mediador.DidNotReceive().Send(Arg.Any<CrearProductoAhorro>(), Arg.Any<CancellationToken>());
        catalogo.NuevoProductoAhorroCommand.Execute(null);
        Assert.False(catalogo.EditorAhorro.EsEdicionAhorro);
        Assert.Equal(string.Empty, catalogo.EditorAhorro.NuevoAhorroNombre);
        Assert.Equal("Vista", catalogo.EditorAhorro.NuevoAhorroTipo);
        Assert.Null(catalogo.EditorAhorro.NuevoAhorroPlazoMeses);
    }

    [Fact]
    public async Task EditarAhorro_AlBorrarDescripcion_SolicitaEliminarla()
    {
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<ActualizarProductoAhorro>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<Guid>.Exitoso(Guid.NewGuid()));
        using var navigation = new NavigationStore();
        var catalogo = Catalogo(mediador, navigation);
        await catalogo.CargaActual;
        var producto = new ProductoAhorroDto(Guid.NewGuid(), "Vista", "Descripción anterior", "Vista", 2, 0, null, true,
            NombreCorto: "VIST");
        catalogo.EditarTasaAhorroCommand.Execute(producto);
        catalogo.EditorAhorro.NuevoAhorroDescripcion = " ";

        await catalogo.EditorAhorro.GuardarProductoAhorroCommand.ExecuteAsync(null);

        await mediador.Received(1).Send(Arg.Is<ActualizarProductoAhorro>(c =>
            c.ProductoId == producto.Id && c.EliminarDescripcion && c.Descripcion == null), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task EditarAhorro_ConRetencionYDatos_EnviaUnaSolaOperacion()
    {
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<ActualizarProductoAhorro>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<Guid>.Exitoso(Guid.NewGuid()));
        using var navigation = new NavigationStore();
        var catalogo = Catalogo(mediador, navigation);
        await catalogo.CargaActual;
        var producto = new ProductoAhorroDto(Guid.NewGuid(), "Vista", null, "Vista", 2, 0, null, true,
            RetieneImpuesto: false, NombreCorto: "VIST");
        catalogo.EditarTasaAhorroCommand.Execute(producto);
        catalogo.EditorAhorro.NuevoAhorroNombre = "Vista nueva";
        catalogo.EditorAhorro.NuevoAhorroRetieneImpuesto = true;

        await catalogo.EditorAhorro.GuardarProductoAhorroCommand.ExecuteAsync(null);

        await mediador.Received(1).Send(Arg.Is<ActualizarProductoAhorro>(c =>
            c.ProductoId == producto.Id && c.Nombre == "Vista nueva" && c.RetieneImpuesto == true), Arg.Any<CancellationToken>());
        await mediador.DidNotReceive().Send(Arg.Any<ActualizarRetencionProductoAhorro>(), Arg.Any<CancellationToken>());
        await mediador.DidNotReceive().Send(Arg.Any<ActualizarTasaAhorro>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GuardadoPendiente_PropagaEstadoOcupadoAlCatalogo_YLoLiberaAlTerminar()
    {
        var mediador = Substitute.For<IMediator>();
        var pendiente = new TaskCompletionSource<Resultado<Guid>>(TaskCreationOptions.RunContinuationsAsynchronously);
        mediador.Send(Arg.Any<CrearProductoCredito>(), Arg.Any<CancellationToken>()).Returns(pendiente.Task);
        using var navigation = new NavigationStore();
        var catalogo = Catalogo(mediador, navigation);
        await catalogo.CargaActual;
        catalogo.NuevoProductoCreditoCommand.Execute(null);
        catalogo.EditorCredito.NuevoCreditoNombre = "Microcrédito";
        var cambios = new List<string?>();
        catalogo.PropertyChanged += (_, e) => cambios.Add(e.PropertyName);

        var guardado = catalogo.EditorCredito.GuardarProductoCreditoCommand.ExecuteAsync(null);

        Assert.True(((IBusyState)catalogo).IsBusy);
        Assert.Equal("Creando nueva línea de crédito...", ((IBusyState)catalogo).BusyMessage);
        Assert.Contains(nameof(IBusyState.IsBusy), cambios);
        Assert.False(catalogo.EditorCredito.GuardarProductoCreditoCommand.CanExecute(null));
        pendiente.SetResult(Resultado<Guid>.Exitoso(Guid.NewGuid()));
        await guardado;
        Assert.False(((IBusyState)catalogo).IsBusy);
        Assert.True(catalogo.EditorCredito.GuardarProductoCreditoCommand.CanExecute(null));
    }
}
