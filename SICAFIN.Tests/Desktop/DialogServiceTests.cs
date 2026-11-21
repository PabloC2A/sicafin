using System;
using System.Windows.Input;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MediatR;
using NSubstitute;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Captaciones.Aportes;
using SICAFIN.Desktop.ViewModels.Configuracion.Catalogos;
using SICAFIN.Desktop.ViewModels.Configuracion.Productos;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Desktop.ViewModels.Personal;
using SICAFIN.Desktop.ViewModels.Socios;
using SICAFIN.Desktop.Views.Dialogs;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Desktop;

/// <summary>
/// Los ViewModels nunca hacen <c>new XDialogViewModel</c>: piden el diálogo a
/// <see cref="IDialogService"/>, lo que permite sustituirlo y verificar qué se mostró.
/// </summary>
public sealed class DialogServiceTests
{
    [Fact]
    public void MostrarSelectorSocio_PresentaModalConBusquedaInicial()
    {
        var mediador = Substitute.For<IMediator>();
        using var store = new NavigationStore();
        var servicio = new DialogService(mediador, store);

        servicio.MostrarSelectorSocio(_ => { }, "1710034065");

        var dialogo = Assert.IsType<SocioSelectorDialogViewModel>(store.CurrentModalViewModel);
        Assert.Equal("1710034065", dialogo.SearchText);
    }

    [Fact]
    public Task SelectorSocio_PaginarConTecladoMantieneUnFocoUtil() => HeadlessAvalonia.EjecutarAsync(async () =>
    {
        var mediador = Substitute.For<IMediator>();
        var socio = new SocioOperativoDto(Guid.CreateVersion7(), "CLI-01", "prueba", "Socio de prueba", "Activo");
        mediador.Send(Arg.Any<BuscarSociosOperativos>(), Arg.Any<CancellationToken>())
            .Returns(c => Resultado<ListaPaginada<SocioOperativoDto>>.Exitoso(
                new([socio], 7, c.Arg<BuscarSociosOperativos>().Pagina, 6, 2)));
        using var store = new NavigationStore();
        new DialogService(mediador, store).MostrarSelectorSocio(_ => { });
        var vm = Assert.IsType<SocioSelectorDialogViewModel>(store.CurrentModalViewModel);
        var view = new SocioSelectorDialogView { DataContext = vm };
        var window = new Window { Width = 820, Height = 700, Content = view };
        try
        {
            window.Show();
            await vm.CargaActual.WaitAsync(TimeSpan.FromSeconds(10));
            Dispatcher.UIThread.RunJobs();
            var siguiente = view.GetVisualDescendants().OfType<Button>()
                .Single(b => AutomationProperties.GetName(b) == "Página siguiente de socios");
            Assert.True(siguiente.Focus());

            window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            await vm.CargaActual.WaitAsync(TimeSpan.FromSeconds(10));
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(2, vm.CurrentPage);
            Assert.Same(view.FindControl<TextBox>("SearchInput"), window.FocusManager!.GetFocusedElement());
        }
        finally { window.Close(); }
    });

    [Fact]
    public void MostrarDialogoSocio_PresentaModalConPadreYModo()
    {
        var mediador = Substitute.For<IMediator>();
        using var store = new NavigationStore();
        var servicio = new DialogService(mediador, store);
        var padre = new SocioFichaViewModel(mediador, new SesionActual(), store, Substitute.For<IDialogService>());
        var confirmar = Substitute.For<ICommand>();
        var cancelar = Substitute.For<ICommand>();

        servicio.MostrarDialogoSocio(
            padre, "Anular cargo", "C-001", ModoDialogoSocio.AnularCargo, confirmar, cancelar, "Anular");

        var dialogo = Assert.IsType<SocioDialogViewModel>(store.CurrentModalViewModel);
        Assert.Same(padre, dialogo.Padre);
        Assert.Equal(ModoDialogoSocio.AnularCargo, dialogo.Modo);
        Assert.Equal("Anular", dialogo.TextoAceptar);
    }

    [Fact]
    public void MostrarDialogoProducto_PresentaModalConPadreYModo()
    {
        var mediador = Substitute.For<IMediator>();
        using var store = new NavigationStore();
        var servicio = new DialogService(mediador, store);
        var padre = new ProductosViewModel(mediador, new SesionActual(), store, Substitute.For<IDialogService>());

        servicio.MostrarDialogoProducto(
            padre, "Nuevo producto de ahorro", "Parámetros.",
            ModoDialogoProducto.Ahorro, Substitute.For<ICommand>(), Substitute.For<ICommand>(), "Crear");

        var dialogo = Assert.IsType<ProductoDialogViewModel>(store.CurrentModalViewModel);
        Assert.Same(padre, dialogo.Padre);
        Assert.True(dialogo.EsAhorro);
    }

    [Fact]
    public void MostrarDialogoCatalogo_PresentaModalConPadreYModo()
    {
        var mediador = Substitute.For<IMediator>();
        using var store = new NavigationStore();
        var servicio = new DialogService(mediador, store);
        var padre = new ConfiguracionCatalogosViewModel(
            mediador, new SesionActual(), store, FechaFija.Defecto, Substitute.For<IDialogService>());

        servicio.MostrarDialogoCatalogo(
            padre, "Nuevo feriado", "Calendario.",
            ModoDialogoCatalogo.Feriado, Substitute.For<ICommand>(), Substitute.For<ICommand>(), "Crear");

        var dialogo = Assert.IsType<CatalogoDialogViewModel>(store.CurrentModalViewModel);
        Assert.Same(padre, dialogo.Padre);
        Assert.True(dialogo.EsFeriado);
        Assert.False(Assert.IsAssignableFrom<SICAFIN.Desktop.Controls.Dialogs.IDrawerDialog>(dialogo).UseDrawer);
    }

    [Fact]
    public void MostrarDialogoPersonal_PresentaModalConPadre()
    {
        var mediador = Substitute.For<IMediator>();
        using var store = new NavigationStore();
        var servicio = new DialogService(mediador, store);
        var padre = new PersonalViewModel(mediador, new SesionActual(), store, Substitute.For<IDialogService>());

        servicio.MostrarDialogoPersonal(
            padre, "Nuevo integrante", "Alta.",
            Substitute.For<ICommand>(), Substitute.For<ICommand>(), "Crear");

        var dialogo = Assert.IsType<PersonalDialogViewModel>(store.CurrentModalViewModel);
        Assert.Same(padre, dialogo.Padre);
        Assert.Equal("Crear", dialogo.TextoAceptar);
    }

    [Fact]
    public void AbrirSelectorSocio_PideDialogoAlServicio_NoAlStore()
    {
        var mediador = Substitute.For<IMediator>();
        using var store = new NavigationStore();
        var dialogos = Substitute.For<IDialogService>();
        var vm = new AporteAperturaViewModel(mediador, new SesionActual(), store, dialogos);

        vm.AbrirSelectorSocioCommand.Execute(null);

        dialogos.Received(1).MostrarSelectorSocio(Arg.Any<Action<SocioOperativoDto>>(), string.Empty);
        Assert.Null(store.CurrentModalViewModel);
    }

    [Fact]
    public void NuevoProductoAhorro_PideDialogoAlServicio_NoAlStore()
    {
        var mediador = Substitute.For<IMediator>();
        using var store = new NavigationStore();
        var dialogos = Substitute.For<IDialogService>();
        var vm = new ProductosViewModel(mediador, new SesionActual(), store, dialogos);

        vm.NuevoProductoAhorroCommand.Execute(null);

        dialogos.Received(1).MostrarDialogoProducto(
            vm, "Nuevo producto de ahorro", "Parámetros del producto de ahorro.",
            ModoDialogoProducto.Ahorro, Arg.Any<ICommand>(), Arg.Any<ICommand>(), "Crear");
        Assert.Null(store.CurrentModalViewModel);
    }
    [Theory]
    [InlineData(ModoDialogoCatalogo.RangoMora, false)]
    [InlineData(ModoDialogoCatalogo.Medio, false)]
    [InlineData(ModoDialogoCatalogo.Feriado, false)]
    [InlineData(ModoDialogoCatalogo.Moneda, false)]
    [InlineData(ModoDialogoCatalogo.ConfiguracionGeneral, false)]
    [InlineData(ModoDialogoCatalogo.Cargo, true)]
    [InlineData(ModoDialogoCatalogo.TarifaImpuesto, true)]
    [InlineData(ModoDialogoCatalogo.ParametroProceso, true)]
    public void FormulariosCortos_UsanModalExistente_YExtensosPanelLateral(ModoDialogoCatalogo mode, bool lateral)
        => HeadlessAvalonia.Ejecutar(() =>
    {
        var mediator = Substitute.For<IMediator>();
        using var nav = new NavigationStore();
        var parent = new ConfiguracionCatalogosViewModel(mediator, new SesionActual(), nav,
            FechaFija.Defecto, Substitute.For<IDialogService>());
        var dialog = new CatalogoDialogViewModel(parent, "Formulario", "Datos", mode,
            Substitute.For<ICommand>(), Substitute.For<ICommand>());
        var view = new SICAFIN.Desktop.Views.Configuracion.Catalogos.CatalogoDialogView { DataContext = dialog };
        var window = new Avalonia.Controls.Window { Width = 900, Height = 750, Content = view };
        try
        {
            window.Show(); Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            Assert.Equal(lateral, dialog.UseDrawer);
            var shell = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(view)
                .OfType<SICAFIN.Desktop.Controls.Dialogs.FormDialogShell>().Single();
            Assert.Equal(lateral, shell.Classes.Contains("drawer-form"));
        }
        finally { window.Close(); }
    });
}
