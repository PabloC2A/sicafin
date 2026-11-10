using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MediatR;
using NSubstitute;
using SICAFIN.Application.Productos.Consultas;
using SICAFIN.Application.Productos.Dtos;
using SICAFIN.Desktop.Controls;
using SICAFIN.Desktop.Controls.Tables;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Configuracion.Productos;
using SICAFIN.Desktop.Views.Configuracion.Productos;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Desktop.Controles;

public sealed class PaginacionProductosTests
{
    [Fact]
    public Task ProductosCredito_PaginacionDelCrudMantieneFuenteYComandos()
        => HeadlessAvalonia.EjecutarAsync(async () =>
    {
        var mediator = Substitute.For<IMediator>();
        var productos = Enumerable.Range(1, 10).Select(i => new ProductoCreditoDto(
            Guid.NewGuid(), $"Crédito {i}", "Detalle", 15, 3, 500, 20000, 36, true, true, 365)).ToArray();
        mediator.Send(Arg.Any<ListarProductosCredito>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<ProductoCreditoDto>>.Exitoso(productos));
        mediator.Send(Arg.Any<ListarProductosAhorro>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<ProductoAhorroDto>>.Exitoso([]));
        mediator.Send(Arg.Any<ListarProductosAporte>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<ProductoAporteDto>>.Exitoso([]));
        mediator.Send(Arg.Any<ListarProductosPendientesDeHabilitar>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<ProductoPendienteDto>>.Exitoso([]));
        using var nav = new NavigationStore();
        var vm = new ProductosViewModel(mediator, new SesionActual(), nav, Substitute.For<IDialogService>());
        await vm.CargaActual;
        var view = new ProductosView { DataContext = vm };
        var window = new Window { Width = 1100, Height = 900, Content = new ScrollViewer { Content = view } };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            var crud = view.FindControl<CrudTable>("GuideCreditProducts")!;
            var pie = Assert.IsType<PaginationControl>(crud.TableFooter);
            Assert.True(pie.IsEffectivelyVisible);
            Assert.Same(vm.PaginadorCredito, pie.DataContext);
            var siguiente = pie.GetVisualDescendants().OfType<Button>().Single(b => ReferenceEquals(b.Command, vm.PaginadorCredito.NextPageCommand));
            siguiente.Command!.Execute(null);
            Assert.Equal(2, vm.PaginadorCredito.CurrentPage);
            Assert.Equal(2, vm.PaginadorCredito.Elementos.Count);
        }
        finally { window.Close(); }
    });
}
