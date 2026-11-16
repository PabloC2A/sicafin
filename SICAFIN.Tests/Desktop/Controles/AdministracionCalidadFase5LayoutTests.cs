using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MediatR;
using NSubstitute;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Desktop.Controls;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Configuracion.Cajas;
using SICAFIN.Desktop.ViewModels.Configuracion.Sucursales;
using SICAFIN.Desktop.Views.Configuracion.Cajas;
using SICAFIN.Desktop.Views.Configuracion.Sucursales;
using SICAFIN.Domain.Common;
using SICAFIN.Tests.Desktop.ViewModels;

namespace SICAFIN.Tests.Desktop.Controles;

public sealed class AdministracionCalidadFase5LayoutTests
{
    [Theory]
    [InlineData(520, false)]
    [InlineData(900, false)]
    [InlineData(520, true)]
    [InlineData(900, true)]
    public Task CamposDeSucursalYEquipo_SeAdaptanSinCambiarSusBindings(int ancho, bool oscuro)
        => HeadlessAvalonia.EjecutarAsync(async () =>
    {
        var m = Substitute.For<IMediator>(); var sucursal = AdministracionFase5Datos.Sucursal();
        m.Send(Arg.Any<ListarSucursales>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<SucursalDto>>.Exitoso([sucursal]));
        m.Send(Arg.Any<ListarCajas>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<CajaDto>>.Exitoso([]));
        using var nav = new NavigationStore(); var dialogos = new DialogService(m, nav); var sesion = AdministracionFase5Datos.Sesion();
        var sucursales = new SucursalesViewModel(m, sesion, nav, dialogos); await sucursales.CargaActual;
        sucursales.AbrirCrearCommand.Execute(null); sucursales.NuevaCalle = "Av. Universitaria";
        Verificar(new SucursalDialogView { DataContext = nav.CurrentModalViewModel }, "Calle", "Ciudad");
        nav.CloseModal();
        var cajas = new ConfiguracionCajasViewModel(m, sesion, nav, dialogos); await cajas.CargaActual;
        cajas.AbrirFormularioCommand.Execute(null);
        Verificar(new EquipoRegistroView { DataContext = nav.CurrentModalViewModel }, "Nombre del equipo", "Sucursal");
        nav.CloseModal();

        void Verificar(Control view, string primero, string segundo)
        {
            var window = new Window { Width = ancho, Height = 850, RequestedThemeVariant = oscuro ? ThemeVariant.Dark : ThemeVariant.Light,
                Content = new ScrollViewer { Content = view } };
            try
            {
                window.Show(); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
                var campos = view.GetVisualDescendants().OfType<Control>().Where(c => c is TextBox or ComboBox).ToArray();
                var a = Assert.Single(campos, c => AutomationProperties.GetName(c) == primero);
                var b = Assert.Single(campos, c => AutomationProperties.GetName(c) == segundo);
                var origen = a.TranslatePoint(default, view)!.Value; var destino = b.TranslatePoint(default, view)!.Value;
                if (ancho < 600) Assert.True(destino.Y > origen.Y);
                else Assert.InRange(Math.Abs(destino.Y - origen.Y), 0, 1);
                foreach (var campo in new[] { a, b })
                {
                    var punto = campo.TranslatePoint(default, view)!.Value;
                    Assert.InRange(punto.X + campo.Bounds.Width, 1, view.Bounds.Width + 1);
                    Assert.True(campo.Bounds.Height >= 42);
                }
            }
            finally { window.Close(); }
        }
    });

    [Theory]
    [InlineData(720, false)]
    [InlineData(1280, false)]
    [InlineData(720, true)]
    [InlineData(1280, true)]
    public Task Sucursales_EncabezadoYFilasConservanSusCincoColumnas(int ancho, bool oscuro)
        => HeadlessAvalonia.EjecutarAsync(async () =>
    {
        var m = Substitute.For<IMediator>();
        m.Send(Arg.Any<ListarSucursales>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<SucursalDto>>.Exitoso([AdministracionFase5Datos.Sucursal()]));
        using var nav = new NavigationStore(); var vm = new SucursalesViewModel(m, AdministracionFase5Datos.Sesion(), nav, new DialogService(m, nav)); await vm.CargaActual;
        var view = new SucursalesView { DataContext = vm };
        var window = new Window { Width = ancho, Height = 850, RequestedThemeVariant = oscuro ? ThemeVariant.Dark : ThemeVariant.Light,
            Content = new ScrollViewer { Content = view } };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            var table = view.FindControl<StandardTable>("GuideTable")!;
            var header = Assert.IsType<Grid>(table.Header); var rows = Assert.IsType<ListBox>(table.Rows);
            var row = Assert.Single(rows.GetVisualDescendants().OfType<Grid>(), g => g.ColumnDefinitions.Count == 5);
            for (var i = 0; i < 5; i++) Assert.InRange(Math.Abs(header.ColumnDefinitions[i].ActualWidth - row.ColumnDefinitions[i].ActualWidth), 0, 1);
            Assert.InRange(view.Bounds.Width, 1, window.ClientSize.Width + 1);
        }
        finally { window.Close(); }
    });
}
