using Avalonia;
using Avalonia.Controls;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MediatR;
using NSubstitute;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Desktop.Controls.Forms;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Socios;
using SICAFIN.Desktop.Views.Socios;
using SICAFIN.Tests.Desktop.ViewModels;

namespace SICAFIN.Tests.Desktop.Controles;

public sealed class SociosCalidadFase6LayoutTests
{
    [Theory]
    [InlineData(520, false)]
    [InlineData(900, false)]
    [InlineData(520, true)]
    [InlineData(900, true)]
    public void CobroYExoneracion_SelectorCompartidoConservaValorYDisposicion(int ancho, bool oscuro)
        => HeadlessAvalonia.Ejecutar(() =>
    {
        var m = Substitute.For<IMediator>(); using var nav = new NavigationStore();
        var padre = new SocioFichaViewModel(m, SociosFase6Datos.Sesion(), nav, new DialogService(m, nav));
        var efectivo = new MedioPagoDto(Guid.NewGuid(), "Efectivo", null, true, 1, true);
        var transferencia = new MedioPagoDto(Guid.NewGuid(), "Transferencia bancaria", null, false, 2, true);
        padre.MediosPagoCobro.Add(efectivo); padre.MediosPagoCobro.Add(transferencia);
        foreach (var modo in new[] { ModoDialogoSocio.CobroCargo, ModoDialogoSocio.ExonerarCargo })
        {
            padre.DlgCobroMedioId = efectivo.Id;
            var modal = new SocioDialogViewModel(padre, "Cargo del socio", "", modo, padre.CancelarDialogoCommand, padre.CancelarDialogoCommand);
            var view = new SocioDialogView { DataContext = modal };
            var window = new Window { Width = ancho, Height = 850, RequestedThemeVariant = oscuro ? ThemeVariant.Dark : ThemeVariant.Light,
                Content = new ScrollViewer { Content = view } };
            try
            {
                window.Show(); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
                var selector = Assert.Single(view.GetVisualDescendants().OfType<MedioPagoSelector>(), c => c.IsEffectivelyVisible);
                Assert.Equal(efectivo.Id, selector.SelectedValue);
                selector.SelectedItem = transferencia; Dispatcher.UIThread.RunJobs();
                Assert.Equal(transferencia.Id, padre.DlgCobroMedioId);
                var inicio = selector.TranslatePoint(default, view)!.Value;
                Assert.InRange(inicio.X + selector.Bounds.Width, 1, view.Bounds.Width + 1);
                Assert.True(selector.Bounds.Height >= 42);
            }
            finally { window.Close(); modal.Desactivar(); }
        }
    });
}
