using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SICAFIN.Escritorio.Controles.Tablas;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Contabilidad;

public sealed partial class ContabilidadUxPruebas
{
    [Theory]
    [InlineData(620)]
    [InlineData(1080)]
    [InlineData(1560)]
    public Task PlanConservaColumnasYAccionAccesibleEnAnchosRepresentativos(double ancho) =>
        AsistentePresentacionAvalonia.EnVentanaAsync(
            canal =>
            {
                var modelo = new PantallaContabilidadViewModel(canal);
                modelo.PaginadorPlanCuentas.RefrescarFuente([
                    new FilaPlanCuentaTabla(Guid.CreateVersion7().ToString("D"), "110105", "Caja general", 3, "1101", "Deudora", "Desde 01/01/2026", true, true)]);
                return (modelo, new PantallaContabilidad { DataContext = modelo });
            },
            vista =>
            {
                var modelo = Assert.IsType<PantallaContabilidadViewModel>(vista.DataContext);
                var tabla = Assert.IsType<TablaEstandar>(vista.FindControl<TablaEstandar>("TablaPlanCuentas"));
                var encabezado = Assert.IsType<Grid>(tabla.Encabezado);
                Assert.Equal(7, encabezado.ColumnDefinitions.Count);
                Assert.True(tabla.AnchoMinimoContenido >= 840);
                var lista = Assert.Single(tabla.GetVisualDescendants().OfType<ListBox>());
                Assert.Single(lista.Items);
                var boton = vista.GetVisualDescendants().OfType<Button>().FirstOrDefault(b =>
                    AutomationProperties.GetName(b) == "Usar esta cuenta como cuenta padre");
                Assert.NotNull(boton);
                Assert.NotNull(boton!.Command);
                var xaml = File.ReadAllText(Path.Combine(BuscarRaizRepositorio(), "src", "SICAFIN.Escritorio", "Pantallas", "Contabilidad", "PantallaContabilidad.axaml"));
                Assert.Contains("AutomationProperties.Name=\"Usar esta cuenta como cuenta padre\"", xaml, StringComparison.Ordinal);
                Assert.Contains("ColumnDefinitions=\"112,1.6*,62,96,112,155,88\"", xaml, StringComparison.Ordinal);
                Assert.Contains("AutomationProperties.Name=\"Procesando operación contable\"", xaml, StringComparison.Ordinal);
                Assert.NotNull(modelo.UsarCuentaComoPadreFilaCommand);
                Assert.True(ancho >= 620);
                Dispatcher.UIThread.RunJobs();
            }, ancho, 760);

    [Fact]
    public void ImportacionNoPresentaUuidYEstadosDeMatrizSeTraducen()
    {
        using var canal = new CanalServicio(new HttpClientHandler());
        using var modelo = new PantallaContabilidadViewModel(canal);
        var raiz = BuscarRaizRepositorio();
        var xaml = File.ReadAllText(Path.Combine(raiz, "src", "SICAFIN.Escritorio", "Pantallas", "Contabilidad", "PantallaContabilidad.axaml"));
        Assert.Contains("ResumenRegistros", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("ItemsSource=\"{Binding RegistrosId}\"", xaml, StringComparison.Ordinal);

        var mapear = typeof(PantallaContabilidadViewModel).GetMethod("TraducirEstadoCartera",
            System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
        Assert.NotNull(mapear);
        Assert.Equal("Por vencer", mapear!.Invoke(null, ["POR_VENCER"]));
        Assert.Equal("No devenga", mapear.Invoke(null, ["NO_DEVENGA"]));
        Assert.Equal("Vencida", mapear.Invoke(null, ["VENCIDA"]));
        Assert.Equal("Castigada", mapear.Invoke(null, ["CASTIGADA"]));
    }

    private static string BuscarRaizRepositorio()
    {
        for (var directorio = new DirectoryInfo(AppContext.BaseDirectory); directorio is not null; directorio = directorio.Parent)
        {
            if (File.Exists(Path.Combine(directorio.FullName, "SICAFIN.slnx")))
            {
                return directorio.FullName;
            }
        }

        throw new DirectoryNotFoundException("No se encontró la raíz del repositorio SICAFIN.");
    }
}
