using System.Globalization;
using Avalonia;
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

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        ActualThemeVariantChanged += AlCambiarTema;
        AlCambiarSerie();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        ActualThemeVariantChanged -= AlCambiarTema;
        base.OnDetachedFromVisualTree(e);
    }

    private void AlCambiarTema(object? sender, EventArgs e) => AlCambiarSerie();

    protected override void AlCambiarSerie()
    {
        if (Serie is not { } serie || VisualGraficoNativo.EstaVacia(serie, Modo))
        {
            Leyenda.ItemsSource = Array.Empty<ItemLeyendaDona>();
            TextoCentroBloque.Text = "—";
            SubCentroBloque.Text = string.Empty;
            return;
        }

        var agrupados = VisualGraficoNativo.AgruparCategorias(serie.Puntos, permitirNegativos: false);
        var totalEntero = VisualGraficoNativo.SumarSaturado(agrupados.Select(static x => Math.Max(0L, x.Valor)));
        var total = agrupados.Sum(static x => (double)Math.Max(0L, x.Valor));
        TextoCentroBloque.Text = !string.IsNullOrWhiteSpace(serie.TextoCentro)
            ? serie.TextoCentro
            : VisualGraficoNativo.FormatearValor(totalEntero, serie.Unidad);
        SubCentroBloque.Text = !string.IsNullOrWhiteSpace(serie.SubCentro) ? serie.SubCentro : "Total";

        var paleta = VisualGraficoNativo.ObtenerPaletaPinceles(ActualThemeVariant);
        var items = new List<ItemLeyendaDona>(agrupados.Count);
        for (var i = 0; i < agrupados.Count; i++)
        {
            var punto = agrupados[i];
            var valor = Math.Max(0L, punto.Valor);
            if (valor <= 0)
            {
                continue;
            }

            var porcentaje = (valor / total * 100.0).ToString("0.0", CultureInfo.InvariantCulture) + "%";
            var pincel = paleta[i % paleta.Length];
            items.Add(new ItemLeyendaDona(
                punto.Etiqueta,
                porcentaje,
                VisualGraficoNativo.FormatearValor(valor, serie.Unidad),
                pincel));
        }

        Leyenda.ItemsSource = items;
    }
}
