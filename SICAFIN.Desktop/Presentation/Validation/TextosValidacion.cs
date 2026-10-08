namespace SICAFIN.Desktop.Presentation.Validation;

/// <summary>
/// Mensajes de validación en lenguaje claro, en un solo lugar.
/// Cambiar aquí aplica a todas las pantallas (31+ validaciones).
/// </summary>
public static class TextosValidacion
{
    public const string ElijaFormaPago = "Elija la forma de pago.";
    public const string ElijaFechaInicio = "Elija la fecha de inicio.";
    public const string ElijaFechaFin = "Elija la fecha de fin.";
    public const string RangoFechasInvalido = "La fecha fin no puede ser anterior al inicio.";
    public const string ReferenciaNoEfectivo = "Para pagos sin efectivo escriba el número de referencia o comprobante.";

    public static string Escriba(string nombreCampo) => $"Escriba {nombreCampo}.";

    public static string MontoMayorACero(string nombre = "monto") => $"El {nombre} debe ser mayor a $ 0.00.";
}
