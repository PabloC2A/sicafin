namespace SICAFIN.Desktop.Controls.Charts;

/// <summary>Entradas y salidas de un día, con una escala común para compararlas.</summary>
public sealed record DiaFlujoGrafico(
    string Fecha,
    double Entradas,
    double Salidas,
    string TextoEntradas,
    string TextoSalidas,
    double Maximo)
{
    public string AccesibilidadEntradas => $"Entradas del {Fecha}: {TextoEntradas}";
    public string AccesibilidadSalidas => $"Salidas del {Fecha}: {TextoSalidas}";
}
