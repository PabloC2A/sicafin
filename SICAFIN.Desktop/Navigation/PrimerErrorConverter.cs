using System;
using System.Collections;
using System.Globalization;
using Avalonia.Data.Converters;

namespace SICAFIN.Desktop.Navigation;

/// <summary>
/// Primer mensaje de validación para textos de error inline bajo el campo
/// (equivalente al mat-error de Mifos).
/// Entrada: la colección <c>DataValidationErrors.Errors</c> del control.
/// Salida: el primer mensaje como string, o null si no hay errores.
/// Receta: Text="{Binding #campo.(DataValidationErrors.Errors),
/// Converter={x:Static nav:PrimerErrorConverter.Instancia}}"
/// con IsVisible="{Binding #campo.(DataValidationErrors.HasErrors)}".
/// </summary>
public sealed class PrimerErrorConverter : IValueConverter
{
    public static readonly PrimerErrorConverter Instancia = new();

    private PrimerErrorConverter()
    {
    }

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is IEnumerable errores)
        {
            foreach (object? error in errores)
            {
                if (error is string mensaje)
                {
                    return mensaje;
                }

                if (error is Exception excepcion)
                {
                    return excepcion.Message;
                }

                if (error is not null)
                {
                    return error.ToString();
                }
            }
        }

        return null;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException("Solo conversión hacia la vista.");
}
