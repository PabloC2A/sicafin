using System.Collections.ObjectModel;
using Avalonia.Controls;
using Avalonia.Input;
using SICAFIN.Contratos.Reportes;

namespace SICAFIN.Escritorio.Controles.Graficos;

public sealed partial class DialogoDatosGrafico : Window
{
    public ObservableCollection<FilaDatosGrafico> Filas { get; } = [];

    public DialogoDatosGrafico()
    {
        InitializeComponent();
        DataContext = this;
        KeyDown += AlPulsarTecla;
    }

    public DialogoDatosGrafico(SerieTableroDatos serie) : this()
    {
        foreach (var fila in GraficoNativoBase.CrearFilas(serie))
        {
            Filas.Add(fila);
        }
        Titulo.Text = serie.Titulo;
        Subtitulo.Text = serie.Subtitulo;
    }

    private void AlCerrar(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => Close();

    private void AlPulsarTecla(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Close();
            e.Handled = true;
        }
    }
}
