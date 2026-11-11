using MediatR;
using NSubstitute;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Application.Productos.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Configuracion.Productos;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class CargosProductoAhorroViewModelTests
{
    [Fact]
    public async Task ConsultaFallida_MuestraErrorYNoPresentaCatalogoVacioComoReal()
    {
        var mediator = Substitute.For<IMediator>();
        mediator.Send(Arg.Any<ListarCargos>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<CargoDto>>.Fallido(DomainError.Invalid("Consulta fallida")));
        using var nav = new NavigationStore();
        var producto = new ProductoAhorroDto(Guid.NewGuid(), "Ahorro", null, "Vista", 1m, 0m, null, false);
        var vm = new CargosProductoAhorroViewModel(mediator, new SesionActual(), nav, producto, _ => Task.CompletedTask);
        await vm.CargaActual;
        Assert.True(vm.HayErrorCarga);
        Assert.False(vm.CatalogoCargado);
        Assert.Contains("No se pudieron cargar", vm.ErrorCarga);
        Assert.Contains("Consulta fallida", nav.MensajeNotificacion);
    }
}
