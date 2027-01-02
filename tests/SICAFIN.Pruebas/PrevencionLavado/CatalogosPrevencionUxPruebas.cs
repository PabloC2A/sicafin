using System.Net.Http;
using System.Xml.Linq;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SICAFIN.Escritorio;
using SICAFIN.Escritorio.Controles.Dialogos;
using SICAFIN.Escritorio.Controles.Tablas;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.PrevencionLavado;

public sealed class CatalogosPrevencionUxPruebas
{
    private static readonly string DirectorioCatalogos = Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "SICAFIN.Escritorio", "Pantallas", "PrevencionLavado");

    [Theory]
    [InlineData("ListasControl")]
    [InlineData("FactoresRiesgo")]
    [InlineData("SenalesAlerta")]
    public void AccionesDeFilaMuestranDetalleCentrado(string pantalla)
    {
        var documento = XDocument.Load(Path.Combine(DirectorioCatalogos, $"Pantalla{pantalla}.axaml"));
        var encabezado = Assert.Single(documento.Descendants(), e => (string?)e.Attribute("Text") == "ACCIONES");
        Assert.Equal("Center", (string?)encabezado.Attribute("TextAlignment"));
        var boton = Assert.Single(documento.Descendants(), e => ((string?)e.Attribute("Classes"))?.Contains("boton-accion-fila", StringComparison.Ordinal) == true);
        Assert.Equal("Ver detalle", (string?)boton.Attribute("AutomationProperties.Name"));
        Assert.Equal("Ver detalle", (string?)boton.Attribute("ToolTip.Tip"));
        Assert.DoesNotContain(boton.Descendants(), e => e.Name.LocalName == "Flyout");
        Assert.Contains("VerDetalle", (string?)boton.Attribute("Command") ?? string.Empty, StringComparison.Ordinal);
    }

    [Fact]
    public Task BotonVerDetalleAbreModalEnPanelFlotanteDentroDelViewportYRestauraFocoAlCerrar() =>
        SesionAvalonia.Ejecutar(() =>
        {
            using var canal = new CanalServicio(new HttpClientHandler());
            var modelo = new PantallaFactoresRiesgoViewModel(canal);
            modelo.PaginadorFactores.RefrescarFuente(
                [new FilaFactorRiesgoTabla("interno", "Canal", new string('x', 600), 125, 1)]);
            var vista = new PantallaFactoresRiesgo { DataContext = modelo };
            var contenido = new ContentControl
            {
                ContentTemplate = new LocalizadorVistas(),
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Stretch,
            };
            contenido.DataContext = modelo;
            contenido.Bind(ContentControl.ContentProperty, new Avalonia.Data.Binding(nameof(modelo.ModeloFormularioFlotante)));
            var host = new CapaDialogo { Name = "PanelFormularioFlotante", DataContext = modelo };
            host.Bind(CapaDialogo.AnchoPreferidoProperty, new Avalonia.Data.Binding(nameof(modelo.AnchoFormularioFlotante)));
            host.Bind(CapaDialogo.LateralProperty, new Avalonia.Data.Binding(nameof(modelo.FormularioFlotanteEsLateral)));
            host.Bind(CapaDialogo.IsVisibleProperty, new Avalonia.Data.Binding(nameof(modelo.MostrarFormularioFlotante)));
            host.Bind(CapaDialogo.ComandoCerrarProperty, new Avalonia.Data.Binding(nameof(modelo.CerrarFormularioFlotanteCommand)));
            var superficie = new SuperficieModal { Child = contenido };
            host.Children.Add(superficie);
            var raiz = new Grid { Children = { vista, host } };
            var ventana = new Window { Width = 480, Height = 400, Content = raiz };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                var boton = Assert.Single(
                    vista.GetVisualDescendants().OfType<Button>(),
                    b => AutomationProperties.GetName(b) == "Ver detalle");
                boton.BringIntoView();
                Dispatcher.UIThread.RunJobs();
                Assert.True(boton.Focus());
                Assert.NotNull(boton.Command);
                Assert.True(boton.Command.CanExecute(boton.CommandParameter));
                boton.Command.Execute(boton.CommandParameter);
                Dispatcher.UIThread.RunJobs();

                Assert.True(host.IsVisible);
                Assert.Single(host.GetVisualDescendants().OfType<DialogoDetalleRegistro>());
                var origen = superficie.TranslatePoint(default, ventana);
                Assert.NotNull(origen);
                Assert.InRange(origen.Value.X + superficie.Bounds.Width, 1, ventana.ClientSize.Width);
                Assert.InRange(origen.Value.Y + superficie.Bounds.Height, 1, ventana.ClientSize.Height);
                Assert.False(boton.IsFocused);

                ventana.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, string.Empty);
                Dispatcher.UIThread.RunJobs();

                Assert.False(host.IsVisible);
                Assert.True(boton.IsFocused);
            }
            finally
            {
                ventana.Close();
                modelo.Dispose();
            }

            return true;
        });

    [Theory]
    [InlineData("ListasControl")]
    [InlineData("FactoresRiesgo")]
    [InlineData("SenalesAlerta")]
    public void CatalogosNoIncluyenKpiSolitaria(string pantalla)
    {
        var documento = XDocument.Load(Path.Combine(DirectorioCatalogos, $"Pantalla{pantalla}.axaml"));
        Assert.DoesNotContain(documento.Descendants(), e => e.Name.LocalName == "TarjetaKpi");
    }

    [Theory]
    [InlineData("FactoresRiesgo", "TablaFactoresRiesgo", "PaginadorFactores")]
    [InlineData("ListasControl", "TablaListasControl", "PaginadorListas")]
    [InlineData("SenalesAlerta", "TablaSenalesAlerta", "PaginadorSenales")]
    public void CatalogosMantienenEncabezadosYFilasConColumnasAlineadas(string pantalla, string tabla, string paginador)
    {
        var documento = XDocument.Load(Path.Combine(DirectorioCatalogos, $"Pantalla{pantalla}.axaml"));
        var definiciones = documento.Descendants().Where(e => (string?)e.Attribute("ColumnDefinitions") is not null)
            .Select(e => (string)e.Attribute("ColumnDefinitions")!).ToArray();

        Assert.Contains(documento.Descendants(), e => e.Attributes().Any(a => a.Name.LocalName == "Name" && a.Value == tabla));
        Assert.Contains(documento.Descendants(), e => e.Attribute("ItemsSource")?.Value.Contains(paginador, StringComparison.Ordinal) == true);
        Assert.NotEmpty(definiciones);
        Assert.All(definiciones, d => Assert.Equal(definiciones[0], d));
    }

    [Theory]
    [InlineData("FactorRiesgo")]
    [InlineData("ListaControl")]
    [InlineData("SenalAlerta")]
    public void FormulariosDeCatalogoSonBrevesYUsanControlesAdaptativos(string formulario)
    {
        var documento = XDocument.Load(Path.Combine(DirectorioCatalogos, "Dialogos", $"Dialogo{formulario}.axaml"));
        Assert.Contains(documento.Descendants(), e => e.Name.LocalName == "DialogoFormulario");
        Assert.Contains(documento.Descendants(), e => e.Name.LocalName == "GrillaCamposAdaptativa");
        Assert.Contains(documento.Descendants(), e => (string?)e.Attribute("Content") is string texto && texto.StartsWith("Registrar", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(620)]
    [InlineData(1080)]
    [InlineData(1560)]
    public Task TablasPobladasConservanFilasYKpiEnTresAnchos(int ancho) => SesionAvalonia.EjecutarAsync(() =>
    {
        using var canal = new CanalServicio(new HttpClientHandler());
        var factor = new PantallaFactoresRiesgoViewModel(canal);
        var lista = new PantallaListasControlViewModel(canal);
        var senal = new PantallaSenalesAlertaViewModel(canal);
        factor.PaginadorFactores.RefrescarFuente([new FilaFactorRiesgoTabla("interno", "Canal", "Descripción representativa", 125, 1)]);
        lista.PaginadorListas.RefrescarFuente([new FilaListaControlTabla("interno", "Fuente institucional", "2026-12-17")]);
        senal.PaginadorSenales.RefrescarFuente([new FilaSenalAlertaTabla("interno", "COD-01", "Descripción representativa", "Tipología")]);

        var vistas = new UserControl[]
        {
            new PantallaFactoresRiesgo { DataContext = factor },
            new PantallaListasControl { DataContext = lista },
            new PantallaSenalesAlerta { DataContext = senal },
        };
        foreach (var vista in vistas)
        {
            var ventana = new Window { Content = vista, Width = ancho, Height = 900 };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                var tabla = Assert.Single(vista.GetVisualDescendants().OfType<TablaEstandar>(), t => t.IsEffectivelyVisible);
                Assert.Single(Assert.Single(tabla.GetVisualDescendants().OfType<ListBox>()).Items);
                Assert.True(tabla.Bounds.Width > 0 && tabla.Bounds.Width <= ancho);
                Assert.DoesNotContain(vista.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "Versiones consultadas" || t.Text == "Factores consultados" || t.Text == "Señales consultadas");
            }
            finally { ventana.Close(); }
        }
        factor.Dispose(); lista.Dispose(); senal.Dispose();
        return Task.CompletedTask;
    });
}
