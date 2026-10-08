using SICAFIN.Desktop.Presentation.Validation;
namespace SICAFIN.Desktop.Presentation.Messages;

/// <summary>
/// Textos visibles repetidos en varias pantallas, en un solo lugar.
/// Cambiar aquí aplica a todas las pantallas que los usan.
/// (Los mensajes de validación viven en <see cref="TextosValidacion"/>.)
/// </summary>
public static class TextosComunes
{
    public const string TurnoAbierto = "Turno de caja abierto";
    public const string ElijaSucursal = "Elija la sucursal.";
    public const string ElijaSocio = "Elija el socio.";
    public const string TitularYProducto = "No se pudieron cargar el titular y el producto de la cuenta";
    public const string IngreseNumeroCuentaAhorro = "Ingrese un número de cuenta (ej: AHO-01-000001) para consultar.";
    public const string IngreseNumeroCuenta = "Ingrese un número de cuenta para consultar.";
}
