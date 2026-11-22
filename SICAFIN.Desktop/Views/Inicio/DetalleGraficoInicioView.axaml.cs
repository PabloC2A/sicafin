using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using SICAFIN.Desktop.ViewModels.Inicio;

namespace SICAFIN.Desktop.Views.Inicio;

public sealed partial class DetalleGraficoInicioView : UserControl
{
    public DetalleGraficoInicioView() => AvaloniaXamlLoader.Load(this);

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (this.FindControl<DataGrid>("TablaDetalle") is not { } tabla) return;

        tabla.Columns.Clear();
        if (DataContext is not DetalleGraficoInicioViewModel detalle) return;

        tabla.Columns.Add(Columna("Período", fila => fila.Periodo, numerica: false));
        tabla.Columns.Add(Columna(detalle.EncabezadoValor, fila => fila.Valor));
        if (detalle.EsFlujo)
        {
            tabla.Columns.Add(Columna("Salidas", fila => fila.Salidas));
            tabla.Columns.Add(Columna("Neto", fila => fila.Neto, destacar: true));
        }
    }

    private static DataGridTemplateColumn Columna(string encabezado, Func<FilaDetalleGrafico, string> valor,
        bool numerica = true, bool destacar = false)
    {
        var alineacion = numerica ? TextAlignment.Right : TextAlignment.Left;
        return new DataGridTemplateColumn
        {
            Header = encabezado,
            HeaderTemplate = new FuncDataTemplate<string>((texto, _) => new TextBlock
            {
                Text = texto, TextAlignment = alineacion, TextWrapping = TextWrapping.Wrap
            }),
            MinWidth = numerica ? 96 : 124,
            Width = new DataGridLength(numerica ? 1 : 1.6, DataGridLengthUnitType.Star),
            CellTemplate = new FuncDataTemplate<FilaDetalleGrafico>((fila, _) => new TextBlock
            {
                Text = valor(fila), TextAlignment = alineacion, TextWrapping = TextWrapping.Wrap,
                FontWeight = destacar ? FontWeight.SemiBold : FontWeight.Normal,
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 8)
            })
        };
    }
}
