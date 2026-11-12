using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;

namespace SICAFIN.Desktop.Controls.Layout;

/// <summary>Campos en dos columnas que se apilan cuando el espacio útil es reducido.</summary>
public sealed class AdaptiveFieldsGrid : Grid
{
    private readonly HashSet<Control> _observados = [];
    private bool _reorganizacionPendiente;
    public static readonly StyledProperty<double> CollapseWidthProperty = AvaloniaProperty.Register<AdaptiveFieldsGrid, double>(nameof(CollapseWidth), 600);
    public double CollapseWidth { get => GetValue(CollapseWidthProperty); set => SetValue(CollapseWidthProperty, value); }
    public static readonly StyledProperty<int> MaxColumnsProperty = AvaloniaProperty.Register<AdaptiveFieldsGrid, int>(nameof(MaxColumns), 2);
    public int MaxColumns { get => GetValue(MaxColumnsProperty); set => SetValue(MaxColumnsProperty, value); }
    public static readonly StyledProperty<double> MinColumnWidthProperty = AvaloniaProperty.Register<AdaptiveFieldsGrid, double>(nameof(MinColumnWidth), 260);
    public double MinColumnWidth { get => GetValue(MinColumnWidthProperty); set => SetValue(MinColumnWidthProperty, value); }

    public AdaptiveFieldsGrid()
    {
        ColumnSpacing = 24;
        RowSpacing = 20;
        Children.CollectionChanged += (_, _) =>
        {
            foreach (var anterior in _observados.Where(c => !Children.Contains(c)).ToArray())
            {
                anterior.PropertyChanged -= AlCambiarVisibilidad;
                _observados.Remove(anterior);
            }
            foreach (var control in Children)
                if (_observados.Add(control)) control.PropertyChanged += AlCambiarVisibilidad;
            Reorganizar();
        };
        Reorganizar();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == BoundsProperty) ProgramarReorganizacion();
        else if (change.Property == MaxColumnsProperty || change.Property == CollapseWidthProperty || change.Property == MinColumnWidthProperty) Reorganizar();
    }

    private void AlCambiarVisibilidad(object? sender, AvaloniaPropertyChangedEventArgs change)
    {
        // El binding puede cambiar la visibilidad mientras Avalonia propaga DataContext.
        // Cambiar las definiciones de fila en ese instante modifica el árbol que está recorriendo.
        if (change.Property == IsVisibleProperty)
            ProgramarReorganizacion();
    }

    private void ProgramarReorganizacion()
    {
        // Bounds también puede cambiar durante el layout de otro Grid.
        // No modificar sus definiciones mientras Avalonia mide las celdas.
        if (_reorganizacionPendiente) return;
        _reorganizacionPendiente = true;
        Dispatcher.UIThread.Post(() =>
        {
            _reorganizacionPendiente = false;
            Reorganizar();
        }, DispatcherPriority.Loaded);
    }

    private void Reorganizar()
    {
        var columnas = MaxColumns == 2 ? (Bounds.Width > 0 && Bounds.Width < CollapseWidth ? 1 : 2)
            : Math.Clamp((int)((Bounds.Width + ColumnSpacing) / (Math.Max(1, MinColumnWidth) + ColumnSpacing)), 1, Math.Clamp(MaxColumns, 1, 4));
        var visibles = Children.Where(c => c.IsVisible).ToArray();
        foreach (var oculto in Children.Where(c => !c.IsVisible))
        {
            SetRow(oculto, 0);
            SetColumn(oculto, 0);
        }
        columnas = Math.Min(columnas, Math.Max(1, visibles.Length));
        var filas = (int)Math.Ceiling(visibles.Length / (double)columnas);
        if (ColumnDefinitions.Count != columnas)
            ColumnDefinitions = new ColumnDefinitions(string.Join(",", System.Linq.Enumerable.Repeat("*", columnas)));
        if (RowDefinitions.Count != filas)
        {
            var nuevasFilas = new RowDefinitions();
            for (var i = 0; i < filas; i++) nuevasFilas.Add(new RowDefinition(GridLength.Auto));
            RowDefinitions = nuevasFilas;
        }
        for (var i = 0; i < visibles.Length; i++)
        {
            SetRow(visibles[i], i / columnas);
            SetColumn(visibles[i], i % columnas);
            SetColumnSpan(visibles[i], 1);
        }
    }
}
