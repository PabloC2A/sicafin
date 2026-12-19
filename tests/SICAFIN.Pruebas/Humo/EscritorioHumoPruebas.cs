using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using FluentAvalonia.Styling;
using SICAFIN.Escritorio;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Humo;

[Trait("Categoria", "Humo")]
[Trait("Historia", "U-00")]
[Trait("Categoria", "Escritorio")]
public sealed class EscritorioHumoPruebas
{
    [Fact]
    [Trait("Criterio", "U-00/CA-5")]
    public void Escritorio_Carga() => Ensamblados.CargarYVerificar("SICAFIN.Escritorio");

    [Fact]
    [Trait("Criterio", "U-00/CA-6")]
    public void Arranque_ConfiguraLaAplicacionDeEscritorio()
    {
        var constructor = SICAFIN.Escritorio.Program.BuildAvaloniaApp();

        Assert.Equal(typeof(App), constructor.ApplicationType);
    }

    [Fact]
    [Trait("Criterio", "U-00/CA-6")]
    public async Task Aplicacion_CargaAppAxamlConElTemaUnico()
    {
        var temas = await SesionAvalonia.Ejecutar(() => Application.Current!.Styles.OfType<FluentAvaloniaTheme>().Count());

        Assert.Equal(1, temas);
    }

    [Fact]
    [Trait("Criterio", "U-00/CA-6")]
    public async Task VentanaPrincipal_AbreEnlazadaAlViewModel()
    {
        var (titulo, visible, menu) = await SesionAvalonia.Ejecutar(() =>
        {
            using var modelo = new MainWindowViewModel();
            var ventana = new MainWindow { DataContext = modelo };
            try
            {
                ventana.Show();
                var resultado = (ventana.Title, ventana.IsVisible,
                    ventana.GetLogicalDescendants().OfType<MenuItem>().Select(m => m.Header as string).ToArray());
                return resultado;
            }
            finally
            {
                ventana.Close();
                Dispatcher.UIThread.RunJobs();
            }
        });

        Assert.Equal("SICAFIN", titulo);
        Assert.True(visible);
        Assert.Contains("_Acerca de SICAFIN", menu);
    }

    [Fact]
    [Trait("Criterio", "U-00/CA-10")]
    public async Task VentanaAcercaDe_MuestraLosAvisosDeTerceros()
    {
        var (titulo, texto) = await SesionAvalonia.Ejecutar(() =>
        {
            var ventana = new VentanaAcercaDe();
            try
            {
                ventana.Show();
                var avisos = ventana.GetLogicalDescendants().OfType<SelectableTextBlock>().Single().Text;
                return (ventana.Title, avisos);
            }
            finally
            {
                ventana.Close();
                Dispatcher.UIThread.RunJobs();
            }
        });

        Assert.Equal("Acerca de SICAFIN", titulo);
        Assert.Contains("SICAFIN · Avisos de software de terceros", texto, StringComparison.Ordinal);
        Assert.Contains("Avalonia", texto, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "U-00/CA-6")]
    public void ViewModel_NotificaElCambioDeTitulo()
    {
        var modelo = new MainWindowViewModel();
        var cambios = new List<string?>();
        ((INotifyPropertyChanged)modelo).PropertyChanged += (_, e) => cambios.Add(e.PropertyName);

        Assert.Equal("SICAFIN", modelo.Titulo);
        modelo.Titulo = "SICAFIN · Caja";

        Assert.Equal([nameof(MainWindowViewModel.Titulo)], cambios);
    }
}
