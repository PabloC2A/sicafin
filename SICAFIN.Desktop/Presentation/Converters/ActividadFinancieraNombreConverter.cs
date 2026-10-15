using System;
using System.Globalization;
using Avalonia.Data.Converters;
using SICAFIN.Desktop.ViewModels.Contabilidad;

namespace SICAFIN.Desktop.Presentation.Converters;

public sealed class ActividadFinancieraNombreConverter : IValueConverter
{
    public static ActividadFinancieraNombreConverter Instancia { get; } = new();
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is string codigo ? PlanCuentasViewModel.NombreActividad(codigo) : "Actividad desconocida";
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}
