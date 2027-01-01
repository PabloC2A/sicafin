namespace SICAFIN.Escritorio.Controles.Graficos;

public sealed partial class GraficoLinea : GraficoNativoBase
{
    protected override ModoGraficoNativo Modo => ModoGraficoNativo.Linea;

    public GraficoLinea()
    {
        InitializeComponent();
        ConfigurarGrafico();
    }
}
