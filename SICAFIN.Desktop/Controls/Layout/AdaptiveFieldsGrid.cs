using System;
using Avalonia;
using Avalonia.Controls;

namespace SICAFIN.Desktop.Controls.Layout;

/// <summary>Campos en dos columnas que se apilan cuando el espacio útil es reducido.</summary>
public sealed class AdaptiveFieldsGrid : Grid
{
    public AdaptiveFieldsGrid()
    {
        ColumnSpacing = 24;
        RowSpacing = 20;
        Children.CollectionChanged += (_, _) => Reorganizar();
        Reorganizar();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == BoundsProperty) Reorganizar();
    }

    private void Reorganizar()
    {
        var columnas = Bounds.Width > 0 && Bounds.Width < 600 ? 1 : 2;
        var filas = (int)Math.Ceiling(Children.Count / (double)columnas);
        if (ColumnDefinitions.Count != columnas)
            ColumnDefinitions = new ColumnDefinitions(columnas == 1 ? "*" : "*,*");
        if (RowDefinitions.Count != filas)
        {
            RowDefinitions.Clear();
            for (var i = 0; i < filas; i++) RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        }
        for (var i = 0; i < Children.Count; i++)
        {
            SetRow(Children[i], i / columnas);
            SetColumn(Children[i], i % columnas);
            SetColumnSpan(Children[i], 1);
        }
    }
}
