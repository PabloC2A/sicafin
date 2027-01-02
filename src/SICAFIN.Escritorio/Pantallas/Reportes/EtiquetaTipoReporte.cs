using System.Globalization;
using Avalonia.Data.Converters;

namespace SICAFIN.Escritorio.Pantallas;

public sealed class EtiquetaTipoReporte : IValueConverter
{
    public static EtiquetaTipoReporte Instancia { get; } = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value switch
    {
        "BALANCE_GENERAL" => "Balance general",
        "ESTADO_RESULTADOS" => "Estado de resultados",
        "BALANCE_COMPROBACION" => "Balance de comprobación",
        "MAYOR_GENERAL" => "Mayor general",
        "DIARIO_GENERAL" => "Diario general",
        "SALDOS_AL_CORTE" => "Saldos al corte",
        "FLUJO_EFECTIVO" => "Flujo de efectivo",
        "PRESUPUESTO_CONTRA_REAL" => "Presupuesto contra real",
        "PLAN_DE_CUENTAS" => "Plan de cuentas",
        _ => string.Empty,
    };

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
