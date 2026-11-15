using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using NSubstitute;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Desktop.Controls;
using SICAFIN.Desktop.Controls.Forms;
using SICAFIN.Desktop.Controls.Tables;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.ViewModels.Configuracion;
using SICAFIN.Desktop.Views.Configuracion;
using SICAFIN.Domain.Seguridad;
using SICAFIN.Infrastructure.Respaldo;
using SICAFIN.Desktop.ViewModels;
using SICAFIN.Desktop.ViewModels.Captaciones.Ahorros;
using SICAFIN.Desktop.ViewModels.Captaciones.Aportes;
using SICAFIN.Desktop.Views.Captaciones.Ahorros;
using SICAFIN.Desktop.Views.Captaciones.Aportes;
using SICAFIN.Tests.Desktop.ViewModels;

namespace SICAFIN.Tests.Desktop.Controles;

public sealed class ComponentesCompartidosTests
{
    [Theory]
    [InlineData(720, false)]
    [InlineData(1280, false)]
    [InlineData(720, true)]
    [InlineData(1280, true)]
    public void Respaldos_ColumnasCoincidenYAccionesTienenNombre(int ancho, bool oscuro)
        => HeadlessAvalonia.Ejecutar(() =>
    {
        using var nav = new NavigationStore();
        var sesion = AhorroFase5Datos.Sesion(Permisos.AdminUsuarios);
        var ruta = Path.Combine(Path.GetTempPath(), "sicafin-respaldos-layout-" + Guid.NewGuid().ToString("N"), "copia.db");
        var servicio = new GestorRespaldosLocales(new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder { DataSource = ruta }.ToString(), sesion);
        var vm = new RespaldosViewModel(servicio, sesion, nav) { RecuperacionPendiente = true };
        var respaldo = new RespaldoLocal("sicafin-respaldo-con-nombre-largo-20261114.db", ruta + ".respaldo", new DateTime(2026, 11, 14, 10, 0, 0), 1048576);
        vm.Respaldos.Add(respaldo);
        var view = new RespaldosView { DataContext = vm };
        var window = new Window { Width = ancho, Height = 1000,
            RequestedThemeVariant = oscuro ? ThemeVariant.Dark : ThemeVariant.Light, Content = new ScrollViewer { Content = view } };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            var table = Assert.Single(view.GetVisualDescendants().OfType<StandardTable>());
            var header = Assert.IsType<Grid>(table.Header);
            var rows = Assert.IsType<ItemsControl>(table.Rows);
            var row = Assert.Single(rows.GetVisualDescendants().OfType<Grid>(), grid => grid.ColumnDefinitions.Count == 4);
            for (var i = 0; i < 4; i++)
                Assert.InRange(Math.Abs(header.ColumnDefinitions[i].ActualWidth - row.ColumnDefinitions[i].ActualWidth), 0, 1);
            var action = Assert.Single(row.GetVisualDescendants().OfType<Button>());
            Assert.Same(respaldo, action.CommandParameter);
            Assert.Equal(32, action.Bounds.Width);
            Assert.Equal(32, action.Bounds.Height);
            // Acciones de la vista; los botones internos del template de TextBox
            // o ScrollBar pertenecen a sus propios peers de automatización.
            var buttons = view.GetVisualDescendants().OfType<Button>().Where(button => button.IsEffectivelyVisible
                && (button.Classes.Contains("primary-button") || button.Classes.Contains("secondary-button")
                    || button.Classes.Contains("row-action"))).ToArray();
            Assert.Equal(6, buttons.Length);
            Assert.All(buttons, button => Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(button))));
            Assert.InRange(view.Bounds.Width, 1, window.ClientSize.Width + 1);
        }
        finally { window.Close(); vm.Desactivar(); }
    });

    [Theory]
    [InlineData(false, 720, false)]
    [InlineData(false, 1280, true)]
    [InlineData(true, 720, true)]
    [InlineData(true, 1280, false)]
    public void SelectorNativo_ConservaBindingEnAmbosSentidosYTeclado(bool aporte, int ancho, bool oscuro)
        => HeadlessAvalonia.Ejecutar(() =>
    {
        using var nav = new NavigationStore();
        var mediator = Substitute.For<IMediator>();
        MediosPagoBase vm;
        UserControl view;
        if (aporte)
        {
            var compra = new AporteCompraViewModel(mediator, AporteFase6Datos.Sesion(), nav)
                { Cuenta = AporteFase6Datos.Cuenta() };
            vm = compra;
            view = new AporteCompraView { DataContext = compra };
        }
        else
        {
            var operacion = new AhorroOperacionViewModel(mediator, AhorroFase5Datos.Sesion(), nav, fecha: FechaFija.Defecto)
                { Cuenta = AhorroFase5Datos.Cuenta() };
            vm = operacion;
            view = new AhorroOperacionView { DataContext = operacion };
        }

        var efectivo = new MedioPagoDto(Guid.NewGuid(), "Efectivo", null, true, 1, true);
        var transferencia = new MedioPagoDto(Guid.NewGuid(), "Transferencia bancaria con referencia de comprobante", null, false, 2, true);
        vm.MediosPago.Add(efectivo);
        vm.MediosPago.Add(transferencia);
        vm.MedioPagoId = efectivo.Id;
        var window = new Window { Width = ancho, Height = 1100,
            RequestedThemeVariant = oscuro ? ThemeVariant.Dark : ThemeVariant.Light,
            Content = new ScrollViewer { Content = view } };
        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            var selector = view.FindControl<MedioPagoSelector>("campoMedio")!;
            Assert.True(selector.IsEffectivelyVisible);
            Assert.Same(efectivo, selector.SelectedItem);
            Assert.Equal("Medio de pago", AutomationProperties.GetName(selector));

            vm.MedioPagoId = transferencia.Id;
            Dispatcher.UIThread.RunJobs();
            Assert.Same(transferencia, selector.SelectedItem);
            Assert.True(vm.RequiereBancoYReferencia);
            vm.Banco = "Banco del Litoral";
            vm.Referencia = "TR-20261114-1042";

            selector.SelectedItem = efectivo;
            Assert.Equal(efectivo.Id, vm.MedioPagoId);
            Assert.False(vm.RequiereBancoYReferencia);
            Assert.Null(vm.Banco);
            Assert.Null(vm.Referencia);

            Assert.True(selector.Focus(NavigationMethod.Tab));
            window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
            window.KeyRelease(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
            Dispatcher.UIThread.RunJobs();
            Assert.NotSame(selector, window.FocusManager!.GetFocusedElement());
            Assert.NotNull(window.FocusManager.GetFocusedElement());
            Assert.InRange(view.Bounds.Width, 1, window.ClientSize.Width + 1);
        }
        finally
        {
            window.Close();
            vm.Desactivar();
        }
    });

    [Theory]
    [InlineData(720, false)]
    [InlineData(1280, false)]
    [InlineData(720, true)]
    [InlineData(1280, true)]
    public void Crud_ComparteScrollDeCabeceraYFilaYConservaPieYAccion(int ancho, bool oscuro)
        => HeadlessAvalonia.Ejecutar(() =>
    {
        var invocaciones = 0;
        var accion = new Button { Content = "+", Command = new RelayCommand(() => invocaciones++) };
        accion.Classes.Add("row-action");
        AutomationProperties.SetName(accion, "Agregar cuenta");
        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("3*,1*,48"), ColumnSpacing = 16 };
        header.Children.Add(new TextBlock { Text = "SOCIO" });
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("3*,1*,48"), ColumnSpacing = 16 };
        row.Children.Add(new TextBlock { Text = "María Fernanda Villacís Montenegro", TextWrapping = Avalonia.Media.TextWrapping.Wrap });
        row.Children.Add(accion);
        Grid.SetColumn(accion, 2);
        var footer = new TextBlock { Text = "Mostrando 1 de 1" };
        var rowBorder = new Border { Child = row };
        rowBorder.Classes.Add("data-row");
        var crud = new CrudTable { ContentMinWidth = 900, TableHeader = header, TableRows = rowBorder, TableFooter = footer };
        var window = new Window { Width = ancho, Height = 300,
            RequestedThemeVariant = oscuro ? ThemeVariant.Dark : ThemeVariant.Light, Content = crud };
        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            var table = Assert.Single(crud.GetVisualDescendants().OfType<StandardTable>());
            var viewport = table.FindControl<ScrollViewer>("TableViewport")!;
            Assert.InRange(Math.Abs(header.Bounds.Width - row.Bounds.Width), 0, 1);
            for (var i = 0; i < 3; i++)
                Assert.InRange(Math.Abs(header.ColumnDefinitions[i].ActualWidth - row.ColumnDefinitions[i].ActualWidth), 0, 1);
            Assert.DoesNotContain(footer.GetVisualAncestors(), ancestor => ReferenceEquals(ancestor, viewport));
            Assert.True(footer.IsEffectivelyVisible);
            Assert.False(crud.FindControl<Button>("NuevoButton")!.IsVisible);
            Assert.Equal(32, accion.Bounds.Width);
            Assert.Equal(32, accion.Bounds.Height);
            if (ancho < 900)
            {
                Assert.True(viewport.Extent.Width > viewport.Viewport.Width);
                viewport.Offset = new Vector(100, 0);
                window.UpdateLayout();
                var hp = header.TranslatePoint(default, table)!.Value;
                var rp = row.TranslatePoint(default, table)!.Value;
                Assert.InRange(Math.Abs(hp.X - rp.X), 0, 1);
            }

            accion.Command!.Execute(null);
            Assert.Equal(1, invocaciones);
            Assert.InRange(crud.Bounds.Width, 1, window.ClientSize.Width + 1);
        }
        finally { window.Close(); }
    });
}
