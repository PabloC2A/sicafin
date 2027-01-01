using System.Globalization;
using Avalonia.Controls;
using SICAFIN.Contratos.Reportes;

namespace SICAFIN.Escritorio.Controles.Graficos;

public sealed partial class GraficoDona : GraficoNativoBase
{
    protected override ModoGraficoNativo Modo => ModoGraficoNativo.Dona;

    public GraficoDona()
    {
        InitializeComponent();
        ConfigurarGrafico();
    }

    protected override void AlCambiarSerie()
    {
        if (Serie is not { } serie || serie.Puntos.Count == 0)
        {
            Leyenda.ItemsSource = Array.Empty<ItemLeyendaDona>();
            TextoCentroBloque.Text = "—";
            SubCentroBloque.Text = string.Empty;
            return;
        }

        var agrupados = VisualGraficoNativo.AgruparCategorias(serie.Puntos);
        var totalEntero = VisualGraficoNativo.SumarSaturado(agrupados.Select(static x => Math.Max(0L, x.Valor)));
        var total = agrupados.Sum(static x => (double)Math.Max(0L, x.Valor));
        TextoCentroBloque.Text = !string.IsNullOrWhiteSpace(serie.TextoCentro)
            ? serie.TextoCentro
            : VisualGraficoNativo.FormatearValor(totalEntero, serie.Unidad);
        SubCentroBloque.Text = !string.IsNullOrWhiteSpace(serie.SubCentro) ? serie.SubCentro : "Total";

        var items = new List<ItemLeyendaDona>(agrupados.Count);
        for (var i = 0; i < agrupados.Count; i++)
        {
            var punto = agrupados[i];
            var valor = Math.Max(0L, punto.Valor);
            var porcentaje = total > 0
                ? (valor / total * 100.0).ToString("0.0", CultureInfo.InvariantCulture) + "%"
                : "0.0%";
            var pincel = VisualGraficoNativo.PaletaPinceles[i % VisualGraficoNativo.PaletaPinceles.Length];
            items.Add(new ItemLeyendaDona(
                punto.Etiqueta,
                porcentaje,
                VisualGraficoNativo.FormatearValor(valor, serie.Unidad),
                pincel));
        }

        Leyenda.ItemsSource = items;
    }
}
