using Avalonia;
using Avalonia.Controls;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MediatR;
using NSubstitute;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Desktop.Controls;
using SICAFIN.Desktop.Controls.Dialogs;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.ViewModels.Configuracion.Productos;
using SICAFIN.Desktop.Views.Configuracion.Productos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;
using SICAFIN.Tests.Desktop.ViewModels;

namespace SICAFIN.Tests.Desktop.Controles;

public sealed class ConfiguracionProductoModalTests
{
    [Theory]
    [InlineData(false, 720, false)]
    [InlineData(true, 720, false)]
    [InlineData(false, 1280, true)]
    [InlineData(true, 1280, true)]
    public Task ConfiguracionCompacta_UsaModalCentral_YCanastaMuestraRangos(bool credito, int ancho, bool oscuro)
        => HeadlessAvalonia.EjecutarAsync(async () =>
    {
        var m = Substitute.For<IMediator>();
        var canasta = new CanastaMoraDto(Guid.NewGuid(), "GENERAL", "Cartera General", null, 1);
        m.Send(Arg.Any<ObtenerCanastaProductoCredito>(), Arg.Any<CancellationToken>()).Returns(Resultado<CanastaMoraDto?>.Exitoso(canasta));
        m.Send(Arg.Any<ListarCanastasMora>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<CanastaMoraDto>>.Exitoso([canasta]));
        m.Send(Arg.Any<ListarRangosMora>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<RangoMoraDto>>.Exitoso([
            new(Guid.NewGuid(), "R1", "Atraso medio", 31, 60, 5m, canasta.Id)]));
        m.Send(Arg.Any<ListarGruposImpuestos>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<GrupoImpuestoDto>>.Exitoso([]));
        using var nav = new NavigationStore();
        var vm = new ConfiguracionProductoViewModel(m, CreditoFase7Datos.Sesion(Permisos.CatalogosGestionar), nav,
            Guid.NewGuid(), credito ? "Consumo Familiar" : "DPF Horizonte 90", credito, false, null, _ => Task.CompletedTask);
        await vm.CargaActual;
        var vista = new ConfiguracionProductoView { DataContext = vm };
        using var superficie = new DrawerSurface { Child = vista };
        superficie.Configure(vm.UseDrawer, new Size(ancho, 850), 640, vm);
        var ventana = new Window { Width = ancho, Height = 850, RequestedThemeVariant = oscuro ? ThemeVariant.Dark : ThemeVariant.Light,
            Content = new Grid { Children = { superficie } } };
        try
        {
            ventana.Show(); Dispatcher.UIThread.RunJobs(); ventana.UpdateLayout();
            Assert.False(vm.UseDrawer);
            Assert.InRange(Math.Abs(superficie.Bounds.X - (ventana.ClientSize.Width - superficie.Bounds.Width) / 2), 0, 1);
            Assert.InRange(Math.Abs(superficie.Bounds.Y - (ventana.ClientSize.Height - superficie.Bounds.Height) / 2), 0, 1);
            Assert.True(superficie.Bounds.Height < ventana.ClientSize.Height - 40);
            var shell = vista.GetVisualDescendants().OfType<FormDialogShell>().Single();
            Assert.DoesNotContain("drawer-form", shell.Classes);
            Assert.Equal(!credito, shell.FindControl<Button>("AcceptButton")!.IsEffectivelyVisible);
            if (credito)
            {
                var tabla = vista.FindControl<StandardTable>("RangosCanastaTabla")!;
                var cabecera = Assert.IsType<Grid>(tabla.Header);
                var fila = Assert.IsType<ItemsControl>(tabla.Rows).GetVisualDescendants().OfType<Grid>().Single();
                for (var i = 0; i < 3; i++) Assert.InRange(Math.Abs(cabecera.ColumnDefinitions[i].ActualWidth - fila.ColumnDefinitions[i].ActualWidth), 0, 1);
                Assert.Contains(vista.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "Atraso medio");
            }
        }
        finally { ventana.Close(); vm.Desactivar(); }
    });
}
