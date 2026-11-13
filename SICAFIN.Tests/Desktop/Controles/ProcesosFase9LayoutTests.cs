using Avalonia.Controls;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MediatR;
using NSubstitute;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Desktop.Controls;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Views.Configuracion.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Tests.Desktop.ViewModels;

namespace SICAFIN.Tests.Desktop.Controles;

public sealed class ProcesosFase9LayoutTests
{
    [Theory]
    [InlineData(720, false)]
    [InlineData(1280, false)]
    [InlineData(720, true)]
    [InlineData(1280, true)]
    public Task TableroEHistorialColumnasAlineadas_DatosLargosSinDesbordamiento(int ancho, bool oscuro) => HeadlessAvalonia.EjecutarAsync(async () =>
    {
        var m = Substitute.For<IMediator>(); var fila = ProcesosFase9Datos.Fila("CIERRE-DIARIO: proceso con nombre largo para verificar distribución"); ProcesosFase9Datos.Preparar(m, fila);
        m.Send(Arg.Any<ListarEjecucionesProceso>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<EjecucionProcesoDto>>.Exitoso([
            new(Guid.NewGuid(), fila.ProcesoId, DateTime.UtcNow, null, "EnCurso", new string('x', 240), new string('p', 240))]));
        using var nav = new NavigationStore(); var vm = ProcesosFase9Datos.Crear(m, nav); await vm.CargaActual; await vm.AbrirHistorialProcesoCommand.ExecuteAsync(fila);
        vm.ResultadoCierre = "Último cierre: 03/10/2026\nCargos cobrados: 3 · Sin saldo: 2 · Rechazados: 1";
        var view = new ProcesosCatalogosView { DataContext = vm }; var window = new Window { Width = ancho, Height = 1000, RequestedThemeVariant = oscuro ? ThemeVariant.Dark : ThemeVariant.Light, Content = new ScrollViewer { Content = view } };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            Assert.InRange(view.Bounds.Width, 1, window.ClientSize.Width + 1);
            foreach (var (nombre, columnas) in new[] { ("TableroTable", 4), ("HistorialTable", 3) })
            {
                var tabla = view.FindControl<StandardTable>(nombre)!; Assert.True(tabla.IsVisible);
                var header = Assert.IsType<Grid>(tabla.Header); var rows = Assert.IsType<ItemsControl>(tabla.Rows);
                var row = Assert.Single(rows.GetVisualDescendants().OfType<Grid>(), g => g.ColumnDefinitions.Count == columnas);
                for (var i = 0; i < columnas; i++) Assert.InRange(Math.Abs(header.ColumnDefinitions[i].ActualWidth - row.ColumnDefinitions[i].ActualWidth), 0, 1);
                var viewport = tabla.FindControl<ScrollViewer>("TableViewport")!; Assert.InRange(viewport.Extent.Width - viewport.Viewport.Width, -1, 1);
            }
            Assert.Contains(view.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == new string('x', 240).Insert(0, "Error: "));
            Assert.Contains(view.GetVisualDescendants().OfType<Button>(), b => b.Content as string == "Consultar" && ReferenceEquals(b.CommandParameter, fila));
        }
        finally { window.Close(); vm.Desactivar(); }
    });
}
