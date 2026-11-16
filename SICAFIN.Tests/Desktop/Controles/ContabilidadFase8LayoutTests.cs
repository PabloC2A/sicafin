using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MediatR;
using NSubstitute;
using SICAFIN.Application.Contabilidad.Consultas;
using SICAFIN.Application.Contabilidad.Dtos;
using SICAFIN.Desktop.Controls;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.ViewModels.Contabilidad;
using SICAFIN.Desktop.Views.Contabilidad;
using SICAFIN.Domain.Common;
using SICAFIN.Tests.Desktop.ViewModels;

namespace SICAFIN.Tests.Desktop.Controles;

public sealed class ContabilidadFase8LayoutTests
{
    [Theory]
    [InlineData(720)]
    [InlineData(1280)]
    public void Historial_ColumnasCompartenAnchosYNoDesbordanPagina(int ancho) => HeadlessAvalonia.Ejecutar(() =>
    {
        var mediator = Substitute.For<IMediator>(); var agencia = ContabilidadFase8Datos.Agencia();
        ContabilidadFase8Datos.Preparar(mediator, agencia);
        mediator.Send(Arg.Any<ListarCierresContables>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<CierreContableDto>>.Exitoso([ContabilidadFase8Datos.Cierre(agencia.Id)]));
        using var nav = new NavigationStore(); var vm = new CierresContablesViewModel(mediator, ContabilidadFase8Datos.Sesion(), nav);
        var view = new CierresContablesView { DataContext = vm }; var window = new Window { Width = ancho, Height = 1000, Content = new ScrollViewer { Content = view } };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            var table = Assert.Single(view.GetVisualDescendants().OfType<StandardTable>());
            var header = Assert.IsType<Grid>(table.Header); var rows = Assert.IsType<ItemsControl>(table.Rows);
            var row = Assert.Single(rows.GetVisualDescendants().OfType<Grid>(), g => g.ColumnDefinitions.Count == 4);
            for (var i = 0; i < 4; i++) Assert.InRange(Math.Abs(header.ColumnDefinitions[i].ActualWidth - row.ColumnDefinitions[i].ActualWidth), 0, 1);
            Assert.InRange(view.Bounds.Width, 1, window.ClientSize.Width + 1);
            Assert.Contains(rows.GetVisualDescendants().OfType<Button>(), b => b.IsEnabled && b.Classes.Contains("row-action") && !string.IsNullOrWhiteSpace(Avalonia.Automation.AutomationProperties.GetName(b)));
        }
        finally { window.Close(); vm.Desactivar(); }
    });
}
