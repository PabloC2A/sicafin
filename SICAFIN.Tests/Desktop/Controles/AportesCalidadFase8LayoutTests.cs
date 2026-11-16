using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MediatR;
using NSubstitute;
using SICAFIN.Desktop.Controls.Forms;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.ViewModels.Captaciones.Aportes;
using SICAFIN.Desktop.Views.Captaciones.Aportes;
using SICAFIN.Tests.Desktop.ViewModels;

namespace SICAFIN.Tests.Desktop.Controles;

public sealed class AportesCalidadFase8LayoutTests
{
    [Theory]
    [InlineData(720, false)]
    [InlineData(1280, false)]
    [InlineData(720, true)]
    [InlineData(1280, true)]
    public void LiquidacionYDividendo_MantienenMediosIndependientesYNombreAccesible(int ancho, bool oscuro)
        => HeadlessAvalonia.Ejecutar(() =>
    {
        using var nav = new NavigationStore(); var m = Substitute.For<IMediator>();
        var vm = new AporteMantenimientoViewModel(m, AporteFase6Datos.Sesion(), nav, FechaFija.Defecto) { Cuenta = AporteFase6Datos.Cuenta() };
        var banco = AhorrosCalidadFase7Datos.Banco(); var otro = banco with { Id = Guid.NewGuid(), Nombre = "Cheque certificado" };
        vm.MediosPago.Add(banco); vm.MediosPago.Add(otro); vm.MedioPagoLiquidacionId = banco.Id; vm.MedioPagoDividendoId = otro.Id;
        var view = new AporteMantenimientoView { DataContext = vm };
        var window = new Window { Width = ancho, Height = 1100, RequestedThemeVariant = oscuro ? ThemeVariant.Dark : ThemeVariant.Light, Content = new ScrollViewer { Content = view } };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            var liquidacion = view.FindControl<MedioPagoSelector>("campoMedioLiquidacion")!;
            var dividendo = view.FindControl<MedioPagoSelector>("campoMedioDividendo")!;
            Assert.Equal(banco.Id, liquidacion.SelectedValue); Assert.Equal(otro.Id, dividendo.SelectedValue);
            dividendo.SelectedItem = banco; Dispatcher.UIThread.RunJobs(); Assert.Equal(banco.Id, vm.MedioPagoDividendoId);
            foreach (var selector in new[] { liquidacion, dividendo })
            {
                Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(selector)));
                Assert.True(selector.Bounds.Height >= 42);
                Assert.InRange(selector.TranslatePoint(default, view)!.Value.X + selector.Bounds.Width, 1, view.Bounds.Width + 1);
            }
            Assert.Equal(liquidacion.Bounds.Height, dividendo.Bounds.Height);
        }
        finally { window.Close(); }
    });
}
