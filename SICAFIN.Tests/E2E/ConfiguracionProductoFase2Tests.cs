using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Productos.Comandos;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Configuracion.Productos;

namespace SICAFIN.Tests.E2E;

public sealed class ConfiguracionProductoFase2Tests : E2EJourneyTest
{
    [Fact]
    public async Task Canasta_ConsultaPersistida_RechazaSobrescritura_YExigePermiso()
    {
        var world = await MundoLogueadoAsync("canasta-fase2");
        var product = await Send(world, new CrearProductoCredito("Crédito fase 2", 12m, 100m, 5000m, 12, world.Usuario));
        Exitoso(product, "Crear producto");
        var basket = await Send(world, new CrearCanastaMora("F2", "Canasta fase 2", 1, null, world.Usuario));
        Exitoso(basket, "Crear canasta");
        Exitoso(await Send(world, new CrearRangoMora("F2-R", "Atraso medio", 31, 60, 5m, basket.Valor, world.Usuario)), "Crear rango");
        var before = await Send(world, new ObtenerCanastaProductoCredito(product.Valor));
        Exitoso(before, "Consultar producto sin canasta");
        Assert.Null(before.Valor);
        using var scope = world.Boot.Services.CreateScope();
        var nav = scope.ServiceProvider.GetRequiredService<NavigationStore>();
        var vm = new ConfiguracionProductoViewModel(scope.ServiceProvider.GetRequiredService<IMediator>(),
            scope.ServiceProvider.GetRequiredService<SesionActual>(), nav, product.Valor, "Crédito fase 2", true, false, null,
            _ => Task.CompletedTask);
        await vm.CargaActual;
        vm.CanastaSeleccionada = vm.Canastas.Single(c => c.Id == basket.Valor);
        await vm.GuardarCommand.ExecuteAsync(null);
        Assert.False(vm.HayError);
        var after = await Send(world, new ObtenerCanastaProductoCredito(product.Valor));
        Exitoso(after, "Consultar asociación persistida");
        Assert.Equal(basket.Valor, after.Valor!.Id);
        var consulta = new ConfiguracionProductoViewModel(scope.ServiceProvider.GetRequiredService<IMediator>(),
            scope.ServiceProvider.GetRequiredService<SesionActual>(), nav, product.Valor, "Crédito fase 2", true, false, null, _ => Task.CompletedTask);
        await consulta.CargaActual;
        Assert.False(consulta.HayError);
        Assert.False(consulta.MostrarGuardar);
        Assert.Equal("Atraso medio", Assert.Single(consulta.RangosCanasta).Nombre);
        Assert.Equal("31–60 días", Assert.Single(consulta.RangosCanasta).Dias);
        Assert.False((await Send(world, new MapearProductoCanasta(product.Valor, basket.Valor, world.Usuario))).EsExitoso);
        var denied = await Enviar(world, new ObtenerCanastaProductoCredito(product.Valor), world.Sesion with { Permisos = [] });
        Assert.False(denied.EsExitoso);
        var unknown = await Send(world, new ObtenerCanastaProductoCredito(Guid.NewGuid()));
        Assert.False(unknown.EsExitoso);
    }
}
