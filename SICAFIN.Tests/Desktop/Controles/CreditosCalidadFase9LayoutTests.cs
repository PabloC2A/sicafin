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
using SICAFIN.Desktop.ViewModels.Creditos;
using SICAFIN.Desktop.Views.Creditos;
using SICAFIN.Desktop.Views.Creditos.Cartera;
using SICAFIN.Tests.Desktop.ViewModels;

namespace SICAFIN.Tests.Desktop.Controles;

public sealed class CreditosCalidadFase9LayoutTests
{
    [Theory]
    [InlineData(720, false)]
    [InlineData(1280, false)]
    [InlineData(720, true)]
    [InlineData(1280, true)]
    public Task PagosDeCredito_CompartenSelectorConIdentidadYSeleccionConservadas(int ancho, bool oscuro)
        => HeadlessAvalonia.EjecutarAsync(async () =>
    {
        var m = Substitute.For<IMediator>(); using var nav = new NavigationStore(); var sesion = CreditoFase7Datos.Sesion();
        var medio = AhorrosCalidadFase7Datos.Banco();
        var aprobacion = new CreditoAprobacionViewModel(m, sesion, nav) { Credito = CreditoFase7Datos.Credito("Aprobado") };
        aprobacion.MediosPago.Add(medio); aprobacion.MedioPagoDesembolsoId = medio.Id;
        Verificar(new CreditoAprobacionView { DataContext = aprobacion }, medio.Id);
        var cobro = new CreditoCobranzaViewModel(m, sesion, nav) { Credito = CreditoFase7Datos.Credito("Activo") with { SaldoAFavor = 25m } };
        cobro.MediosPago.Add(medio); cobro.MedioPagoId = medio.Id;
        Verificar(new CreditoCobranzaView { DataContext = cobro }, medio.Id);
        var cartera = CreditoFase7Datos.Cartera(m, nav, sesion); await cartera.CargaActual; cartera.MediosPago.Add(medio);
        cartera.Credito = CreditoFase7Datos.Credito("Activo") with { Garantes = [new(Guid.NewGuid(), "María Fernanda Benalcázar Villavicencio", "1710034065", 100m)] };
        cartera.Garantes.MedioCobroGarante = medio;
        Verificar(new GarantesCarteraView { DataContext = cartera.Garantes }, medio.Id);
        var cargos = new CargosCarteraView { DataContext = cartera.GestionCredito };
        var ventanaCargos = new Window { Width = ancho, Height = 1100, RequestedThemeVariant = oscuro ? ThemeVariant.Dark : ThemeVariant.Light, Content = new ScrollViewer { Content = cargos } };
        try
        {
            ventanaCargos.Show(); Dispatcher.UIThread.RunJobs(); ventanaCargos.UpdateLayout();
            var momento = cargos.FindControl<ComboBox>("campoMomentoCargo")!;
            Assert.Equal("Vencimiento", momento.SelectedValue);
            Assert.Equal("Al vencer", Assert.IsType<OpcionCargoCredito>(momento.SelectedItem).Nombre);
            momento.SelectedItem = cartera.GestionCredito.MomentosCargoCredito[0]; Dispatcher.UIThread.RunJobs();
            Assert.Equal("Desembolso", cartera.GestionCredito.CargoCreditoMomento);
        }
        finally { ventanaCargos.Close(); }

        void Verificar(Control view, Guid id)
        {
            var window = new Window { Width = ancho, Height = 1100, RequestedThemeVariant = oscuro ? ThemeVariant.Dark : ThemeVariant.Light, Content = new ScrollViewer { Content = view } };
            try
            {
                window.Show(); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
                var selectores = view.GetVisualDescendants().OfType<MedioPagoSelector>().Where(s => s.IsEffectivelyVisible).ToArray();
                Assert.NotEmpty(selectores);
                foreach (var selector in selectores)
                {
                    Assert.Equal(id, selector.SelectedValue);
                    Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(selector)));
                    Assert.True(selector.Bounds.Height >= 42);
                    Assert.InRange(selector.TranslatePoint(default, view)!.Value.X + selector.Bounds.Width, 1, view.Bounds.Width + 1);
                }
            }
            finally { window.Close(); }
        }
    });
}
