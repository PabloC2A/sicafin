using Avalonia.Controls;

namespace SICAFIN.Escritorio.Controles.Graficos;

public sealed partial class GraficoComparativo : GraficoNativoBase
{
    protected override ModoGraficoNativo Modo => ModoGraficoNativo.Comparativo;

    public GraficoComparativo()
    {
        InitializeComponent();
        ConfigurarGrafico();
    }

    protected override void AlCambiarSerie()
    {
        base.AlCambiarSerie();
        var esIngresosGastos = string.Equals(Serie?.Clave, "INGRESOS_GASTOS", StringComparison.Ordinal);
        var mostrarNeto = Serie is { Puntos.Count: > 0 } s && s.Puntos.Any(static p => p.ValorTerciario != 0);
        if (this.FindControl<TextBlock>("LeyendaPrimaria") is { } primaria)
        {
            primaria.Text = esIngresosGastos ? "Ingresos" : "Entradas";
        }
        if (this.FindControl<TextBlock>("LeyendaSecundaria") is { } secundaria)
        {
            secundaria.Text = esIngresosGastos ? "Gastos" : "Salidas";
        }
        if (this.FindControl<TextBlock>("LeyendaNetoTexto") is { } netoTexto)
        {
            netoTexto.Text = esIngresosGastos ? "Resultado" : "Flujo neto";
        }
        if (this.FindControl<StackPanel>("LeyendaNeto") is { } netoPanel)
        {
            netoPanel.IsVisible = mostrarNeto;
        }
    }
}
