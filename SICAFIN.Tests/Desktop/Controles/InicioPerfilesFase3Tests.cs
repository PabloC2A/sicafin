using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NSubstitute;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.ViewModels.Inicio;
using SICAFIN.Desktop.Views.Inicio;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;
using SICAFIN.Tests.Desktop.ViewModels;
using SICAFIN.Tests.Soporte;

namespace SICAFIN.Tests.Desktop.Controles;

public sealed class InicioPerfilesFase3Tests
{
    public static TheoryData<string, int, bool> Perfiles()
    {
        var datos = new TheoryData<string, int, bool>();
        foreach (var perfil in new[] { "caja", "consulta", "gestion", "minimo" })
        foreach (var ancho in new[] { 720, 1280 })
        foreach (var oscuro in new[] { false, true })
            datos.Add(perfil, ancho, oscuro);
        return datos;
    }

    [Theory]
    [MemberData(nameof(Perfiles))]
    public Task Inicio_OrdenaAccesosYSeccionesSinHuecos(string perfil, int ancho, bool oscuro)
        => HeadlessAvalonia.EjecutarAsync(async () =>
        {
            string[] permisos = perfil switch
            {
                "caja" => [Permisos.AhorrosOperar],
                "consulta" => [Permisos.ClientesConsultar, Permisos.CreditosConsultar],
                "gestion" => [Permisos.InicioInstitucional, Permisos.InicioMayoresAhorros],
                _ => [Permisos.ReportesVer]
            };
            using var nav = new NavigationStore();
            var sesion = CreditoFase7Datos.Sesion(permisos);
            var vm = new InicioViewModel(InicioFinancieroViewModelTests.Mediador(), nav, FechaFija.Defecto, sesion);
            vm.Activar();
            await vm.CargaActual;
            var vista = new InicioView { DataContext = vm };
            var ventana = new Window
            {
                Width = ancho, Height = 1000, RequestedThemeVariant = oscuro ? ThemeVariant.Dark : ThemeVariant.Light,
                Content = new ScrollViewer { Content = vista }
            };
            try
            {
                ventana.Show(); Dispatcher.UIThread.RunJobs(); ventana.UpdateLayout();
                Assert.InRange(vista.Bounds.Width, 1, ventana.ClientSize.Width + 1);
                Assert.Equal(perfil != "gestion", vm.HayAccesos);
                var caja = vista.FindControl<UniformGrid>("CajaGrid")!;
                Assert.Equal(perfil == "caja", caja.IsEffectivelyVisible);
                var kpis = vista.FindControl<UniformGrid>("KpiGrid")!;
                Assert.Equal(perfil is "consulta" or "gestion", kpis.IsEffectivelyVisible);
                foreach (var grid in vista.GetVisualDescendants().OfType<UniformGrid>().Where(g => g.IsEffectivelyVisible))
                {
                    var visibles = grid.Children.Count(c => c.IsVisible);
                    Assert.InRange(grid.Columns, 1, Math.Max(1, visibles));
                    Assert.All(grid.Children.Where(c => c.IsVisible), c => Assert.True(c.Bounds.Width > 0));
                }
                var accesos = vista.FindControl<ItemsControl>("AccesosInicio")!.GetVisualDescendants().OfType<Button>().ToArray();
                Assert.Equal(vm.AccesosInicio.Count, accesos.Length);
                Assert.All(accesos, b => Assert.True(b.Bounds.Height >= 42));
                if (perfil == "minimo")
                {
                    Assert.False(vm.HayBloques);
                    Assert.Equal("Reportes", Assert.Single(vm.AccesosInicio).Titulo);
                }
            }
            finally { ventana.Close(); vm.Desactivar(); }
        });

    [Fact]
    public Task RevocarAcceso_RecuperaFocoEnInicio()
        => HeadlessAvalonia.EjecutarAsync(async () =>
        {
            using var nav = new NavigationStore();
            var sesion = CreditoFase7Datos.Sesion(Permisos.ClientesConsultar);
            var vm = new InicioViewModel(InicioFinancieroViewModelTests.Mediador(), nav, FechaFija.Defecto, sesion);
            vm.Activar();
            await vm.CargaActual;
            var vista = new InicioView { DataContext = vm };
            var ventana = new Window { Width = 900, Height = 800, Content = vista };
            try
            {
                ventana.Show(); Dispatcher.UIThread.RunJobs(); ventana.UpdateLayout();
                var filtro = vista.GetVisualDescendants().OfType<ComboBox>().First(c => c.IsEffectivelyVisible);
                filtro.Focus();
                Assert.Same(filtro, ventana.FocusManager!.GetFocusedElement());
                sesion.Iniciar(sesion.Sesion! with { Permisos = [] });
                Dispatcher.UIThread.RunJobs(); ventana.UpdateLayout();
                Assert.False(filtro.IsEffectivelyVisible);
                Assert.Same(vista, ventana.FocusManager.GetFocusedElement());
            }
            finally { ventana.Close(); vm.Desactivar(); }
        });
}
