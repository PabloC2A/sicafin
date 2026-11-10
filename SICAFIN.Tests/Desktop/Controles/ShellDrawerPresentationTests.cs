using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using NSubstitute;
using SICAFIN.Desktop.Bootstrap;
using SICAFIN.Desktop.Controls.Dialogs;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.Shell;
using SICAFIN.Desktop.ViewModels.Configuracion.Catalogos;
using SICAFIN.Desktop.ViewModels.Inicio;

namespace SICAFIN.Tests.Desktop.Controles;

public sealed class ShellDrawerPresentationTests
{
    [Fact]
    public void Shell_AplicaLaPosicionAntesDelPrimerLayout_YRangoUsaModalCentrado()
        => HeadlessAvalonia.Ejecutar(() =>
    {
        var mediator = Substitute.For<IMediator>();
        using var nav = new NavigationStore();
        var session = new SesionActual();
        var home = new InicioViewModel(mediator, nav, FechaFija.Defecto);
        var factory = Substitute.For<IViewModelFactory>();
        factory.Crear<InicioViewModel>().Returns(home);
        using var shell = new MainShellViewModel(nav, mediator, session, factory, FechaFija.Defecto);
        var parent = new ConfiguracionCatalogosViewModel(mediator, session, nav, FechaFija.Defecto, Substitute.For<IDialogService>());
        var view = new MainShellView { DataContext = shell };
        var window = new Window { Width = 1280, Height = 900, Content = view };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            var surface = view.FindControl<DrawerSurface>("ModalSurface")!;
            nav.ShowModal(new CatalogoDialogViewModel(parent, "Tarifa", "Datos", ModoDialogoCatalogo.TarifaImpuesto,
                new RelayCommand(() => { }), new RelayCommand(nav.CloseModal)));
            // Check before dispatcher/layout: the first frame must already have the final position.
            Assert.Equal(HorizontalAlignment.Right, surface.HorizontalAlignment);
            Assert.Equal(new Thickness(0), surface.Margin);
            Assert.Equal(560, surface.Width);
            window.UpdateLayout();
            Assert.InRange(surface.Bounds.Right, view.Bounds.Width - 1, view.Bounds.Width + 1);
            Assert.Equal(0, surface.Bounds.Top);
            Assert.Equal(view.Bounds.Height, surface.Bounds.Height);
            window.Width = 360; window.Height = 560;
            Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            Assert.InRange(surface.Bounds.Width, 359, 361);
            window.Width = 1280; window.Height = 900;
            Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            Assert.InRange(surface.Bounds.Width, 559, 561);
            Assert.InRange(surface.Bounds.Height, 899, 901);
            var formScroll = System.Linq.Enumerable.Single(
                Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(view).OfType<ScrollViewer>(), c => c.Name == "FormScroll");
            Assert.True(formScroll.MaxHeight >= 600);

            nav.CloseModal();
            nav.ShowModal(new CatalogoDialogViewModel(parent, "Nuevo rango de atraso", "Datos", ModoDialogoCatalogo.RangoMora,
                new RelayCommand(() => { }), new RelayCommand(nav.CloseModal)));
            Assert.Equal(HorizontalAlignment.Center, surface.HorizontalAlignment);
            Assert.Equal(new Thickness(24), surface.Margin);
            Assert.Equal(1, surface.Opacity);
            for (var i = 0; i < 12; i++)
            {
                nav.CloseModal();
                nav.ShowModal(new CatalogoDialogViewModel(parent, "Parámetros", "Datos", ModoDialogoCatalogo.ParametroProceso,
                    new RelayCommand(() => { }), new RelayCommand(nav.CloseModal)));
                window.Width = i % 2 == 0 ? 420 : 1280;
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                Assert.True(surface.Bounds.Width <= 560);
                Assert.InRange(surface.Bounds.Right, view.Bounds.Width - 1, view.Bounds.Width + 1);
                nav.CloseModal();
                Assert.True(surface.EntranceAnimation.IsCompletedSuccessfully);
                Assert.Equal(1, surface.Opacity);
            }

        }
        finally { nav.CloseModal(); window.Close(); }
    });
}
