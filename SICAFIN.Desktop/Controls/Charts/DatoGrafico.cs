namespace SICAFIN.Desktop.Controls.Charts;

/// <summary>
/// Dato graficable del tablero: etiqueta, valor numérico, texto ya
/// formateado para mostrar y color hex de la paleta institucional.
/// </summary>
public sealed record DatoGrafico(
    string Etiqueta,
    double Valor,
    string TextoValor,
    string ColorHex)
{
    public string? Detalle { get; init; }
    public int Cantidad { get; init; }
    public double Porcentaje { get; init; }
    public string? TextoPorcentaje { get; init; }
}
