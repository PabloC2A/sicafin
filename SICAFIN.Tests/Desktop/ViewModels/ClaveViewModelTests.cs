using MediatR;
using NSubstitute;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Seguridad;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class ClaveViewModelTests
{
    private static ClaveViewModel CrearViewModel(
        IMediator mediador, NavigationStore navigationStore, string claveActual, string claveNueva, string confirmacion)
    {
        var vm = new ClaveViewModel(mediador, ContabilidadFase8Datos.Sesion(SICAFIN.Domain.Seguridad.Permisos.ClientesConsultar), navigationStore)
        {
            ClaveActual = claveActual,
            ClaveNueva = claveNueva,
            Confirmacion = confirmacion,
        };
        return vm;
    }

    [Theory]
    [InlineData("", "nueva123", "nueva123", "ClaveActual")]
    [InlineData("actual123", "", "", "ClaveNueva")]
    public async Task CambiarClaveAsync_FaltaActualONueva_MuestraErrorInlineYNoLlamaMediator(
        string claveActual, string claveNueva, string confirmacion, string propiedadConError)
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore, claveActual, claveNueva, confirmacion);

        await vm.CambiarClaveCommand.ExecuteAsync(null);

        Assert.True(vm.HasErrors);
        Assert.NotEmpty(vm.GetErrors(propiedadConError));
        Assert.False(vm.CambiarClaveCommand.CanExecute(null));
        await mediador.DidNotReceive().Send(Arg.Any<CambiarClave>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CambiarClaveAsync_ClaveNuevaMenorA6Caracteres_MuestraErrorInline()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore, "actual123", "abc12", "abc12");

        await vm.CambiarClaveCommand.ExecuteAsync(null);

        Assert.Equal(
            "La nueva clave debe tener mínimo 6 caracteres.",
            Assert.Single(vm.GetErrors("ClaveNueva")));
        await mediador.DidNotReceive().Send(Arg.Any<CambiarClave>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CambiarClaveAsync_ConfirmacionNoCoincide_MuestraErrorInline()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore, "actual123", "nueva123", "otraclave");

        await vm.CambiarClaveCommand.ExecuteAsync(null);

        Assert.Equal(
            "La confirmación no coincide con la nueva clave.",
            Assert.Single(vm.GetErrors("Confirmacion")));
        await mediador.DidNotReceive().Send(Arg.Any<CambiarClave>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CambiarClaveAsync_ComandoExitoso_SolicitaReingresoYLimpiaCampos()
    {
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<CambiarClave>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<Guid>.Exitoso(Guid.NewGuid()));
        using var navigationStore = new NavigationStore();
        bool cierreSolicitado = false;
        navigationStore.CierreSesionSolicitado += () => cierreSolicitado = true;
        var vm = CrearViewModel(mediador, navigationStore, "actual123", "nueva123", "nueva123");

        await vm.CambiarClaveCommand.ExecuteAsync(null);

        Assert.True(cierreSolicitado);
        Assert.Equal("Clave actualizada. Vuelva a ingresar con su nueva contraseña.", navigationStore.MensajeCierreSesion);
        Assert.Equal(string.Empty, vm.ClaveActual);
        Assert.Equal(string.Empty, vm.ClaveNueva);
        Assert.Equal(string.Empty, vm.Confirmacion);
        Assert.False(vm.IsBusy);
    }

    [Fact]
    public async Task CambiarClaveAsync_ComandoFallido_MuestraErrorDelResultadoYNoLimpiaCampos()
    {
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<CambiarClave>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<Guid>.Fallido(new DomainError("CLAVE_INVALIDA", "La clave actual no es correcta.")));
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore, "actualIncorrecta", "nueva123", "nueva123");

        await vm.CambiarClaveCommand.ExecuteAsync(null);

        Assert.False(navigationStore.EsNotificacionExitosa);
        Assert.Equal("La clave actual no es correcta.", navigationStore.MensajeNotificacion);
        Assert.Equal("La clave actual no es correcta.", vm.ErrorCambio);
        Assert.Equal("actualIncorrecta", vm.ClaveActual);
        Assert.False(vm.IsBusy);
    }

    [Fact]
    public async Task CambiarClaveAsync_MediatorLanzaExcepcion_MuestraErrorYNoPropaga()
    {
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<CambiarClave>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<Resultado<Guid>>(new InvalidOperationException("Fallo de conexión.")));
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore, "actual123", "nueva123", "nueva123");

        await vm.CambiarClaveCommand.ExecuteAsync(null);

        Assert.False(navigationStore.EsNotificacionExitosa);
        // El texto técnico no llega al operador: mensaje amigable + referencia al log.
        Assert.DoesNotContain("Fallo de conexión", navigationStore.MensajeNotificacion, StringComparison.Ordinal);
        Assert.StartsWith(NavigationStore.MensajeErrorInesperado, navigationStore.MensajeNotificacion, StringComparison.Ordinal);
        Assert.Contains("referencia", navigationStore.MensajeNotificacion, StringComparison.Ordinal);
        Assert.False(vm.IsBusy);
    }
    [Fact]
    public async Task CambiarClave_CorregirCampo_LimpiaErrorDelServidorParaReintentar()
    {
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<CambiarClave>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<Guid>.Fallido(new DomainError("prueba", "La clave actual no es correcta.")));
        using var store = new NavigationStore();
        var vm = CrearViewModel(mediador, store, "actual123", "nueva123", "nueva123");
        await vm.CambiarClaveCommand.ExecuteAsync(null);
        Assert.NotEmpty(vm.ErrorCambio);
        vm.ClaveActual = "actualCorregida123";
        Assert.Empty(vm.ErrorCambio);
        Assert.True(vm.CambiarClaveCommand.CanExecute(null));
    }
}
