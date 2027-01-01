namespace SICAFIN.Escritorio.Controles.Graficos;

public sealed partial class GraficoComparativo : GraficoNativoBase
{
    protected override ModoGraficoNativo Modo => ModoGraficoNativo.Comparativo;

    public GraficoComparativo()
    {
        InitializeComponent();
        ConfigurarGrafico();
    }
}
