using System;
using System.Windows.Input;
using MediatR;
using NSubstitute;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Captaciones.Aportes;
using SICAFIN.Desktop.ViewModels.Configuracion.Catalogos;
using SICAFIN.Desktop.ViewModels.Configuracion.Productos;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Desktop.ViewModels.Personal;
using SICAFIN.Desktop.ViewModels.Socios;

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

        dialogos.Received(1).MostrarSelectorSocio(Arg.Any<Action<ClienteDto>>(), string.Empty);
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
}
