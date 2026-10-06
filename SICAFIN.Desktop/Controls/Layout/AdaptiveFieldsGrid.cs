using System;
using Avalonia;
using Avalonia.Controls;

namespace SICAFIN.Desktop.Controls.Layout;

/// <summary>Campos en dos columnas que se apilan cuando el espacio útil es reducido.</summary>
public sealed class AdaptiveFieldsGrid : Grid
{
    public static readonly StyledProperty<double> CollapseWidthProperty = AvaloniaProperty.Register<AdaptiveFieldsGrid, double>(nameof(CollapseWidth), 600);
    public double CollapseWidth { get => GetValue(CollapseWidthProperty); set => SetValue(CollapseWidthProperty, value); }
    public static readonly StyledProperty<int> MaxColumnsProperty = AvaloniaProperty.Register<AdaptiveFieldsGrid, int>(nameof(MaxColumns), 2);
    public int MaxColumns { get => GetValue(MaxColumnsProperty); set => SetValue(MaxColumnsProperty, value); }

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
        if (change.Property == BoundsProperty || change.Property == MaxColumnsProperty || change.Property == CollapseWidthProperty) Reorganizar();
    }

    private void Reorganizar()
    {
        var columnas = MaxColumns == 2 ? (Bounds.Width > 0 && Bounds.Width < CollapseWidth ? 1 : 2)
            : Math.Clamp((int)((Bounds.Width + ColumnSpacing) / (260 + ColumnSpacing)), 1, Math.Clamp(MaxColumns, 1, 4));
        var filas = (int)Math.Ceiling(Children.Count / (double)columnas);
        if (ColumnDefinitions.Count != columnas)
            ColumnDefinitions = new ColumnDefinitions(string.Join(",", System.Linq.Enumerable.Repeat("*", columnas)));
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
