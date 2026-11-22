namespace SICAFIN.Desktop.Controls.Notificaciones;

/// <summary>Dimensiones y alineación de la bandeja dentro de la ventana.</summary>
internal static class GeometriaBandeja
{
    public static (double Ancho, double AltoMaximo) Dimensionar(double anchoVentana, double altoVentana)
        => (Math.Min(460, Math.Max(120, anchoVentana - 24)), Math.Clamp(altoVentana - 112, 120, 480));

    public static double AlinearBordeDerecho(double anchoVentana, double anchoBandeja, double bordeCampana)
    {
        var derecha = Math.Min(anchoVentana - 12, Math.Max(anchoBandeja + 12, bordeCampana));
        return derecha - bordeCampana;
    }
}
