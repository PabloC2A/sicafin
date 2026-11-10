using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MediatR;
using NSubstitute;
using SICAFIN.Application.Creditos.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Creditos;
using SICAFIN.Desktop.Views.Creditos.Cartera;

namespace SICAFIN.Tests.Desktop.Controles;

public sealed class CarteraFormLayoutTests
{
    [Theory]
    [InlineData(typeof(BuroCarteraView))]
    [InlineData(typeof(OficialesCarteraView))]
    [InlineData(typeof(CargosCarteraView))]
    [InlineData(typeof(PausasCarteraView))]
    [InlineData(typeof(TraspasosCarteraView))]
    public void CamposYAcciones_CompartenAlturaYElNumeroConservaMargen(Type tipo) => HeadlessAvalonia.Ejecutar(() =>
    {
        using var nav = new NavigationStore();
        var contexto = Substitute.For<IContextoAccionesCartera>();
        contexto.Credito.Returns(new CreditoDto(Guid.NewGuid(), "CRE-01-000008", Guid.NewGuid(), Guid.NewGuid(),
            1000, 1000, 12, 12, "Activo", new DateOnly(2026, 1, 1), null, null, 1000, [], [], [], []));
        var vm = new GestionCarteraPresenter(Substitute.For<IMediator>(), new SesionActual(), nav, contexto);
        var view = (UserControl)Activator.CreateInstance(tipo)!;
        view.DataContext = vm;
        var window = new Window { Width = 1280, Height = 900, Content = new ScrollViewer { Content = view } };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            var campos = view.GetVisualDescendants().OfType<Control>().Where(c => c.IsEffectivelyVisible &&
                (c is ComboBox or NumericUpDown || c is TextBox && !c.GetVisualAncestors().Any(a => a is NumericUpDown or CalendarDatePicker))).ToArray();
            Assert.NotEmpty(campos);
            Assert.All(campos, c => Assert.Equal(48, c.Bounds.Height));
            var acciones = view.GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible && (b.Classes.Contains("primary-button") || b.Classes.Contains("caution-button") || b.Classes.Contains("danger-button"))).ToArray();
            Assert.True(acciones.Length > 0, string.Join(" | ", view.GetVisualDescendants().OfType<Button>().Select(b => $"{b.Content}: {string.Join(",", b.Classes)} visible={b.IsEffectivelyVisible}")));
            Assert.All(acciones, b => Assert.Equal(48, b.Bounds.Height));
            foreach (var numero in campos.OfType<NumericUpDown>())
            {
                var editor = numero.GetVisualDescendants().OfType<TextBox>().Single(t => t.Name == "PART_TextBox");
                Assert.True(editor.Padding.Left >= 12);
                Assert.Equal(Avalonia.Layout.VerticalAlignment.Center, editor.VerticalContentAlignment);
            }
        }
        finally { window.Close(); }
    });
}
