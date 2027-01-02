namespace SICAFIN.Escritorio.Controles.Graficos;

public sealed partial class GraficoBarras : GraficoNativoBase
{
    protected override ModoGraficoNativo Modo => ModoGraficoNativo.Barras;

    public GraficoBarras()
    {
        InitializeComponent();
        ConfigurarGrafico();
    }
}
